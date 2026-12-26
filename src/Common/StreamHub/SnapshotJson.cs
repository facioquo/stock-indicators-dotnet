using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Writes and strictly reads a snapshot's results as JSON, through generated metadata.
/// </summary>
/// <remarks>
/// The metadata comes from <see cref="IndicatorJsonContext"/>, so the path needs no reflection
/// and stays trimming and Native AOT safe. Timestamps are written as stored ticks, so they
/// restore bit-exact under any time zone; finite doubles round-trip exactly, and a NaN comes back
/// as the standard NaN.
/// </remarks>
internal static class SnapshotJson
{
    /// <summary>
    /// Generated metadata bound to the snapshot's strict options.
    /// </summary>
    internal static readonly IndicatorJsonContext Context = new(new JsonSerializerOptions {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new StoredTimestampConverter() }
    });

    /// <summary>
    /// Fails unless the JSON is an array of objects that each hold every member exactly once and nothing else.
    /// </summary>
    /// <param name="json">Results JSON.</param>
    /// <param name="members">The result type's member names.</param>
    /// <exception cref="InvalidDataException">The JSON is not such an array.</exception>
    /// <exception cref="JsonException">The JSON is malformed.</exception>
    internal static void CheckMembers(ReadOnlySpan<byte> json, IReadOnlyCollection<string> members)
        => CheckMembers(json, members, int.MaxValue, string.Empty);

    /// <summary>
    /// Fails unless the JSON is an array of at most <paramref name="maxCount"/> objects that each hold
    /// every member exactly once and nothing else.
    /// </summary>
    /// <remarks>
    /// It counts the objects as it walks them, so an oversized array fails before any result is built.
    /// </remarks>
    /// <param name="json">Results JSON.</param>
    /// <param name="members">The result type's member names.</param>
    /// <param name="maxCount">Most objects the array may hold.</param>
    /// <param name="limit">Names the limit for the error, such as "the cache limit of 150".</param>
    /// <exception cref="InvalidDataException">The JSON is not such an array.</exception>
    /// <exception cref="JsonException">The JSON is malformed.</exception>
    internal static void CheckMembers(
        ReadOnlySpan<byte> json, IReadOnlyCollection<string> members, int maxCount, string limit)
    {
        Utf8JsonReader reader = new(json);

        if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray)
        {
            throw new InvalidDataException("Snapshot results are not a JSON array.");
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        int count = 0;

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new InvalidDataException("A snapshot result is not a JSON object.");
            }

            if (++count > maxCount)
            {
                throw new InvalidDataException($"Snapshot holds more items than {limit}.");
            }

            seen.Clear();

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                string name = ReadName(ref reader);

                if (!members.Contains(name))
                {
                    throw new InvalidDataException($"A snapshot result has the unknown member '{name}'.");
                }

                if (!seen.Add(name))
                {
                    throw new InvalidDataException($"A snapshot result repeats the member '{name}'.");
                }

                reader.Read();
                reader.Skip();
            }

            if (seen.Count != members.Count)
            {
                throw new InvalidDataException("A snapshot result is missing a member.");
            }
        }
    }

    // the reader checks a name's escapes and encoding only when the name is read as a string
    private static string ReadName(ref Utf8JsonReader reader)
    {
        try
        {
            return reader.GetString()
                ?? throw new InvalidDataException("A snapshot result has a member with no name.");
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidDataException("A snapshot result has a member name that is not valid text.", ex);
        }
    }

    /// <summary>
    /// Writes a timestamp as its stored ticks and kind, never through the current time zone.
    /// </summary>
    private sealed class StoredTimestampConverter : JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            try
            {
                return SnapshotCodec.FromStored(reader.GetInt64());
            }
            catch (InvalidDataException ex)
            {
                throw new JsonException(ex.Message, ex);
            }
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            writer.WriteNumberValue(SnapshotCodec.ToStored(value));
        }
    }
}

/// <summary>
/// Snapshot results of one result type.
/// </summary>
/// <typeparam name="T">Result type.</typeparam>
internal static class SnapshotJson<T>
    where T : notnull
{
    private static readonly JsonTypeInfo<IReadOnlyList<T>>? ListInfo
        = SnapshotJson.Context.GetTypeInfo(typeof(IReadOnlyList<T>)) as JsonTypeInfo<IReadOnlyList<T>>;

    private static readonly HashSet<string> Members = ListInfo is null
        ? []
        : [.. ElementInfo.Properties.Where(static p => p.Get is not null).Select(static p => p.Name)];

    /// <summary>
    /// Gets the result type's name and its members' names and types, which a snapshot must match.
    /// </summary>
    internal static string Shape { get; } = ListInfo is null
        ? string.Empty
        : $"{typeof(T).Name}{{{string.Join(",", ElementInfo.Properties
            .Where(static p => p.Get is not null)
            .Select(static p => $"{p.Name}:{TypeName(p.PropertyType)}"))}}}";

    // each enum member with the values its enumerators define: JSON stores an enum as any number
    private static readonly (string Name, Func<object, object?> Get, HashSet<long> Defined)[] EnumProperties = ListInfo is null
        ? []
        : FindEnumProperties();

    private static JsonTypeInfo ElementInfo
        => SnapshotJson.Context.GetTypeInfo(typeof(T))
        ?? throw new NotSupportedException($"{typeof(T).Name} has no generated metadata.");

    /// <summary>
    /// Writes results as a JSON array.
    /// </summary>
    /// <param name="results">Results to write.</param>
    /// <returns>UTF-8 JSON.</returns>
    /// <exception cref="NotSupportedException">The result type has no generated metadata.</exception>
    internal static byte[] Write(T[] results)
        => JsonSerializer.SerializeToUtf8Bytes(results, RequireListInfo());

    /// <summary>
    /// Reads results written by <see cref="Write"/>, refusing anything else.
    /// </summary>
    /// <param name="json">UTF-8 JSON.</param>
    /// <returns>The results.</returns>
    /// <exception cref="InvalidDataException">
    /// The JSON is malformed, or is not an array of complete results with no other members.
    /// </exception>
    /// <exception cref="NotSupportedException">The result type has no generated metadata.</exception>
    internal static T[] Read(ReadOnlySpan<byte> json)
        => Read(json, int.MaxValue, string.Empty);

    /// <summary>
    /// Reads at most <paramref name="maxCount"/> results written by <see cref="Write"/>, refusing anything else.
    /// </summary>
    /// <param name="json">UTF-8 JSON.</param>
    /// <param name="maxCount">Most results the JSON may hold; more fail before any result is built.</param>
    /// <param name="limit">Names the limit for the error, such as "the cache limit of 150".</param>
    /// <returns>The results.</returns>
    /// <exception cref="InvalidDataException">
    /// The JSON is malformed, is not an array of complete results with no other members, holds more than
    /// <paramref name="maxCount"/> results, or holds an enum value its type does not define.
    /// </exception>
    /// <exception cref="NotSupportedException">The result type has no generated metadata.</exception>
    internal static T[] Read(ReadOnlySpan<byte> json, int maxCount, string limit)
    {
        JsonTypeInfo<IReadOnlyList<T>> listInfo = RequireListInfo();
        T[] results;

        try
        {
            SnapshotJson.CheckMembers(json, Members, maxCount, limit);

            results = [.. JsonSerializer.Deserialize(json, listInfo)
                ?? throw new InvalidDataException("Snapshot results are not a JSON array.")];
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Snapshot results cannot be read.", ex);
        }

        ThrowIfEnumUndefined(results);
        return results;
    }

    private static void ThrowIfEnumUndefined(T[] results)
    {
        foreach ((string name, Func<object, object?> get, HashSet<long> defined) in EnumProperties)
        {
            foreach (T result in results)
            {
                if (get(result) is object value
                    && !defined.Contains(Convert.ToInt64(value, CultureInfo.InvariantCulture)))
                {
                    throw new InvalidDataException(
                        $"A snapshot result's {name} holds {value:D}, which its enum type does not define.");
                }
            }
        }
    }

    private static (string Name, Func<object, object?> Get, HashSet<long> Defined)[] FindEnumProperties()
    {
        List<(string, Func<object, object?>, HashSet<long>)> found = [];

        foreach (JsonPropertyInfo property in ElementInfo.Properties)
        {
            Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

            if (type.IsEnum && property.Get is { } get)
            {
                found.Add((property.Name, get, DefinedValues(type)));
            }
        }

        return [.. found];
    }

    private static HashSet<long> DefinedValues(Type enumType)
    {
        Array values = Enum.GetValuesAsUnderlyingType(enumType);
        HashSet<long> defined = [];

        for (int i = 0; i < values.Length; i++)
        {
            defined.Add(Convert.ToInt64(values.GetValue(i), CultureInfo.InvariantCulture));
        }

        return defined;
    }

    private static JsonTypeInfo<IReadOnlyList<T>> RequireListInfo()
        => ListInfo ?? throw new NotSupportedException($"{typeof(T).Name} results cannot be written to a snapshot.");

    // short names, so the shape is the same on every runtime version
    private static string TypeName(Type type)
    {
        Type underlying = Nullable.GetUnderlyingType(type) ?? type;
        string name = underlying.IsEnum ? $"{underlying.Name}[{EnumMembers(underlying)}]" : underlying.Name;
        return underlying == type ? name : $"{name}?";
    }

    // an enum is stored as its number, so inserting or renumbering an enumerator changes what a
    // stored value means; listing them makes that change read as another shape
    private static string EnumMembers(Type enumType)
    {
        string[] names = Enum.GetNames(enumType);
        Array values = Enum.GetValuesAsUnderlyingType(enumType);

        return string.Join(",", names.Select((name, i)
            => string.Create(CultureInfo.InvariantCulture, $"{name}={values.GetValue(i)}")));
    }
}
