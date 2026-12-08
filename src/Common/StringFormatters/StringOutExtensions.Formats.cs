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
    private const string IsoDateTimeOffset = "yyyy'-'MM'-'dd'T'HH':'mm':'ss.FFFFFFFzzz";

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
    /// <see cref="OutType.FixedWidth"/> returns the same table as
    /// <see cref="ToStringOut{T}(IEnumerable{T}, IDictionary{string, string})"/> with default formats.
    /// </para>
    /// <para>
    /// <see cref="OutType.Csv"/> and <see cref="OutType.Json"/> write <c>Timestamp</c> first, read through
    /// <see cref="ISeries"/>, then the public properties the table shows: those without
    /// <see cref="JsonIgnoreAttribute"/> or <see cref="ObsoleteAttribute"/>, in reflection order. Indexers are skipped.
    /// </para>
    /// <para>
    /// CSV writes a header row of names, then one row per element, each line ending with
    /// <see cref="Environment.NewLine"/>. Numbers, dates, and times use the invariant culture at full precision,
    /// with ISO 8601 dates and enum names. A null, NaN, or infinite value is an empty field. Fields are quoted
    /// as RFC 4180 describes: a field holding a comma, double quote, or line break is wrapped in double
    /// quotes, with each inner double quote doubled.
    /// </para>
    /// <para>
    /// JSON writes a compact array of objects. Numbers, dates, times, and enums are formatted as
    /// <see cref="JsonSerializer"/> writes them by default, so <see cref="IndicatorJsonContext"/> reads the
    /// output back, without the omitted obsolete members. A NaN or infinite number is written as <c>null</c>,
    /// which System.Text.Json would otherwise refuse to write.
    /// </para>
    /// <para>
    /// A property holding a type with <see cref="IndicatorJsonContext"/> metadata, such as
    /// <see cref="CandleResult.Candle"/>, is a nested object in JSON and that object's JSON text in CSV.
    /// Any other <see cref="IFormattable"/> type, such as <see cref="Guid"/>, is written with its default
    /// invariant format, as a string in JSON.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="outType"/> is not a defined value.</exception>
    /// <exception cref="NotSupportedException">Thrown when a CSV or JSON property holds a non-null value of a type
    /// neither format can write, such as a list.</exception>
    public static string ToStringOut<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        this IEnumerable<T> source,
        OutType outType)
        where T : ISeries
    {
        ArgumentNullException.ThrowIfNull(source);

        return outType switch {
            OutType.FixedWidth => source.ToStringOut(),
            OutType.Csv => ToCsv(source),
            OutType.Json => ToJson(source),
            _ => throw new ArgumentOutOfRangeException(nameof(outType), outType,
                "Output type must be FixedWidth, Csv, or Json.")
        };
    }

    // Timestamp is written separately, from ISeries, so it is never missing or out of place
    private static PropertyInfo[] GetExportProperties(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type)
        => GetStringOutProperties(type)
            .Where(static p
                => p.Name != nameof(ISeries.Timestamp)
                && p.GetIndexParameters().Length == 0)
            .ToArray();

    private static string ToCsv<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        IEnumerable<T> source)
        where T : ISeries
    {
        PropertyInfo[] properties = GetExportProperties(typeof(T));
        StringBuilder sb = new();

        sb.Append(nameof(ISeries.Timestamp));

        foreach (PropertyInfo property in properties)
        {
            sb.Append(',').Append(CsvField(property.Name));
        }

        sb.AppendLine();

        foreach (T item in source)
        {
            sb.Append(CsvValue(item.Timestamp, nameof(ISeries.Timestamp)));

            foreach (PropertyInfo property in properties)
            {
                sb.Append(',').Append(CsvField(CsvValue(property.GetValue(item), property.Name)));
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static string CsvField(string value)
        => value.AsSpan().ContainsAny(CsvQuotedChars)
            ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : value;

    private static string CsvValue(object? value, string member)
        => value switch {
            null => string.Empty,
            double d => double.IsFinite(d) ? d.ToString(invariantCulture) : string.Empty,
            float f => float.IsFinite(f) ? f.ToString(invariantCulture) : string.Empty,
            Half h => Half.IsFinite(h) ? h.ToString(invariantCulture) : string.Empty,
            DateTime dt => dt.ToString(IsoDateTime, invariantCulture),
            DateTimeOffset dto => dto.ToString(IsoDateTimeOffset, invariantCulture),
            DateOnly d => d.ToString("yyyy'-'MM'-'dd", invariantCulture),
            TimeSpan ts => ts.ToString("c", invariantCulture),
            TimeOnly t => t.ToTimeSpan().ToString("c", invariantCulture),
            string s => s,
            bool b => b.ToString(invariantCulture),
            char c => c.ToString(),
            IFormattable f => f.ToString(null, invariantCulture),
            _ => JsonSerializer.Serialize(value, NestedTypeInfo(value, member))
        };

    private static string ToJson<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        IEnumerable<T> source)
        where T : ISeries
    {
        PropertyInfo[] properties = GetExportProperties(typeof(T));
        ArrayBufferWriter<byte> buffer = new();

        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartArray();

            foreach (T item in source)
            {
                writer.WriteStartObject();
                writer.WriteString(nameof(ISeries.Timestamp), item.Timestamp);

                foreach (PropertyInfo property in properties)
                {
                    writer.WritePropertyName(property.Name);
                    WriteJsonValue(writer, property.GetValue(item), property.Name);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteJsonValue(Utf8JsonWriter writer, object? value, string member)
    {
        switch (value)
        {
            case null:
            case double d when !double.IsFinite(d):
            case float f when !float.IsFinite(f):
            case Half h when !Half.IsFinite(h):
                writer.WriteNullValue();
                break;
            case double d:
                writer.WriteNumberValue(d);
                break;
            case float f:
                writer.WriteNumberValue(f);
                break;
            case decimal m:
                writer.WriteNumberValue(m);
                break;
            case int or long or short or sbyte:
                writer.WriteNumberValue(Convert.ToInt64(value, invariantCulture));
                break;
            case uint or ulong or ushort or byte:
                writer.WriteNumberValue(Convert.ToUInt64(value, invariantCulture));
                break;
            case Int128 or UInt128 or Half:
                // numbers Utf8JsonWriter has no overload for, written as System.Text.Json writes them
                writer.WriteRawValue(((IFormattable)value).ToString(null, invariantCulture));
                break;
            case bool b:
                writer.WriteBooleanValue(b);
                break;
            case string s:
                writer.WriteStringValue(s);
                break;
            case char c:
                writer.WriteStringValue(c.ToString());
                break;
            case DateTime dt:
                writer.WriteStringValue(dt);
                break;
            case DateTimeOffset dto:
                writer.WriteStringValue(dto);
                break;
            case DateOnly d:
                writer.WriteStringValue(d.ToString("yyyy'-'MM'-'dd", invariantCulture));
                break;
            case TimeSpan ts:
                writer.WriteStringValue(ts.ToString("c", invariantCulture));
                break;
            case TimeOnly t:
                writer.WriteStringValue(t.ToTimeSpan().ToString("c", invariantCulture));
                break;
            case Enum e:
                // System.Text.Json writes enums as their number by default
                writer.WriteRawValue(e.ToString("D"));
                break;
            case IFormattable f when IndicatorJsonContext.Default.GetTypeInfo(value.GetType()) is null:
                writer.WriteStringValue(f.ToString(null, invariantCulture));
                break;
            default:
                JsonSerializer.Serialize(writer, value, NestedTypeInfo(value, member));
                break;
        }
    }

    private static JsonTypeInfo NestedTypeInfo(object value, string member)
        => IndicatorJsonContext.Default.GetTypeInfo(value.GetType())
        ?? throw new NotSupportedException(
            $"'{member}' has type '{value.GetType().Name}', which has no CSV or JSON format.");
}
