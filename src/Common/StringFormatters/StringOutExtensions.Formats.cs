using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides extension methods for converting ISeries lists to CSV and JSON strings.
/// </summary>
public static partial class StringOutExtensions
{
    private const string IsoDateTime = "yyyy'-'MM'-'dd'T'HH':'mm':'ss.FFFFFFFK";

    /// <summary>
    /// CSV formats: values stay exact, so there is no rounding as in the table, and dates are ISO 8601.
    /// </summary>
    private static readonly Dictionary<string, string> csvArgs = new()
    {
        { "DateOnly", "yyyy'-'MM'-'dd" },
        { "DateTime", IsoDateTime },
        { "DateTimeOffset", IsoDateTime }
    };

    private static readonly PropertyInfo SeriesTimestamp = typeof(ISeries).GetProperty(nameof(ISeries.Timestamp))!;

    private static readonly SearchValues<char> CsvQuotedChars = SearchValues.Create(",\"\r\n");

    /// <summary>
    /// Converts a list of ISeries to a string in the chosen <see cref="OutType"/> format.
    /// </summary>
    /// <typeparam name="T">Type of elements in the list, which must implement ISeries.</typeparam>
    /// <param name="source">List of ISeries elements to convert.</param>
    /// <param name="outType">Output format.</param>
    /// <returns>The formatted string representation of the list.</returns>
    /// <remarks>
    /// <para>
    /// <see cref="OutType.FixedWidth"/> returns the console table, the same as
    /// <see cref="ToStringOut{T}(IEnumerable{T}, IDictionary{string, string})"/>.
    /// </para>
    /// <para>
    /// <see cref="OutType.Csv"/> returns the console table's columns as comma-separated values: a header row,
    /// then one line per element, each ending with <see cref="Environment.NewLine"/> as in the table. Values use
    /// the invariant culture at full precision, with ISO 8601 dates. Null and NaN values are empty fields, and a
    /// field with a comma, double quote, or line break is quoted with RFC 4180 quoting.
    /// </para>
    /// <para>
    /// <see cref="OutType.Json"/> returns the same JSON as serializing the list with <see cref="IndicatorJsonContext"/>.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="outType"/> is not a defined value.</exception>
    /// <exception cref="NotSupportedException">Thrown for <see cref="OutType.Json"/> when
    /// <see cref="IndicatorJsonContext"/> has no metadata for <typeparamref name="T"/>, such as a custom result type.</exception>
    public static string ToStringOut<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        this IEnumerable<T> source,
        OutType outType)
        where T : ISeries
    {
        ArgumentNullException.ThrowIfNull(source);

        return outType switch {
            OutType.FixedWidth => source.ToStringOut(),
            OutType.Csv => WriteCsv(source as IReadOnlyList<T> ?? [.. source]),
            OutType.Json => WriteJson(source),
            _ => throw new ArgumentOutOfRangeException(nameof(outType), outType,
                "Output type must be FixedWidth, Csv, or Json.")
        };
    }

    /// <summary>
    /// Converts a list of ISeries to comma-separated values.
    /// This is the same as <see cref="ToStringOut{T}(IEnumerable{T}, OutType)"/> with <see cref="OutType.Csv"/>.
    /// </summary>
    /// <typeparam name="T">Type of elements in the list, which must implement ISeries.</typeparam>
    /// <param name="source">List of ISeries elements to convert.</param>
    /// <returns>The console table's columns as CSV text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is <c>null</c>.</exception>
    public static string ToCsv<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        this IEnumerable<T> source)
        where T : ISeries => source.ToStringOut(OutType.Csv);

    /// <summary>
    /// Converts a list of ISeries to JSON.
    /// This is the same as <see cref="ToStringOut{T}(IEnumerable{T}, OutType)"/> with <see cref="OutType.Json"/>.
    /// </summary>
    /// <typeparam name="T">Type of elements in the list, which must implement ISeries.</typeparam>
    /// <param name="source">List of ISeries elements to convert.</param>
    /// <returns>The same JSON as serializing the list with <see cref="IndicatorJsonContext"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is <c>null</c>.</exception>
    /// <exception cref="NotSupportedException">Thrown when <see cref="IndicatorJsonContext"/> has no metadata
    /// for <typeparamref name="T"/>, such as a custom result type.</exception>
    public static string ToJson<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        this IEnumerable<T> source)
        where T : ISeries => source.ToStringOut(OutType.Json);

    private static string WriteCsv<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        IReadOnlyList<T> source)
        where T : ISeries
    {
        (PropertyInfo[] properties, string[][] rows) = FormatColumns(source, args: null, csv: true);

        StringBuilder sb = new();
        sb.AppendJoin(',', properties.Select(static p => CsvField(p.Name))).AppendLine();

        foreach (string[] row in rows)
        {
            sb.AppendJoin(',', row.Select(CsvField)).AppendLine();
        }

        return sb.ToString();
    }

    private static string FormatCsvValue(object? value, string format)
    {
        switch (value)
        {
            case double d when double.IsNaN(d):
            case float f when float.IsNaN(f):
            case Half h when Half.IsNaN(h):
                return string.Empty;

            case null or string or IFormattable:
                return FormatValue(value, format, invariantCulture);

            default:
                // an object without a format provider, such as a candle, writes its text with the current culture
                CultureInfo culture = CultureInfo.CurrentCulture;
                CultureInfo.CurrentCulture = invariantCulture;

                try
                {
                    return FormatValue(value, format, invariantCulture);
                }
                finally
                {
                    CultureInfo.CurrentCulture = culture;
                }
        }
    }

    private static string CsvField(string value)
        => value.AsSpan().ContainsAny(CsvQuotedChars)
            ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : value;

    private static string WriteJson<T>(IEnumerable<T> source)
        where T : ISeries
    {
        JsonTypeInfo<IReadOnlyList<T>> typeInfo =
            IndicatorJsonContext.Default.GetTypeInfo(typeof(IReadOnlyList<T>)) as JsonTypeInfo<IReadOnlyList<T>>
            ?? throw new NotSupportedException(
                $"'{typeof(T).Name}' has no IndicatorJsonContext metadata. Serialize it with your own JsonSerializerContext.");

        return JsonSerializer.Serialize(source as IReadOnlyList<T> ?? [.. source], typeInfo);
    }
}
