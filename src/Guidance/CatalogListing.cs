using System.Globalization;
using System.Text.Json;

#pragma warning disable IDE0072 // Missing cases in switch statement

namespace FacioQuo.Stock.Indicators.Guidance;

internal sealed record CatalogParameter(
    string Name,
    string DataType,
    bool IsRequired,
    string? Default,
    string? Minimum,
    string? Maximum,
    IReadOnlyList<string> Options);

internal sealed record CatalogResult(string DataName, string DisplayName);

// One style of one indicator, as the loaded library version's catalog lists it.
internal sealed record CatalogListing(
    string Id,
    string Name,
    string Style,
    string Category,
    string MethodName,
    string? ResultType,
    IReadOnlyList<CatalogParameter> Parameters,
    IReadOnlyList<CatalogResult> Results)
{
    // Reads the JSON the library's own Catalog.ToJson writes.
    internal static List<CatalogListing> Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);

        return [.. document.RootElement.EnumerateArray().Select(listing => new CatalogListing(
            String(listing, "uiid") ?? string.Empty,
            String(listing, "name") ?? string.Empty,
            String(listing, "style") ?? string.Empty,
            String(listing, "category") ?? string.Empty,
            String(listing, "methodName") ?? string.Empty,
            String(listing, "resultRecordType"),
            [.. Array(listing, "parameters").Select(p => new CatalogParameter(
                String(p, "parameterName") ?? string.Empty,
                String(p, "dataType") ?? string.Empty,
                p.TryGetProperty("isRequired", out JsonElement required) && required.ValueKind == JsonValueKind.True,
                String(p, "defaultValue"),
                String(p, "minimum"),
                String(p, "maximum"),
                Options(p)))],
            [.. Array(listing, "results").Select(r => new CatalogResult(
                String(r, "dataName") ?? string.Empty,
                String(r, "displayName") ?? string.Empty))]))];
    }

    private static JsonElement[] Array(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray()]
            : [];

    private static List<string> Options(JsonElement parameter) =>
        parameter.TryGetProperty("enumOptions", out JsonElement options) && options.ValueKind == JsonValueKind.Object
            ? [.. options.EnumerateObject().Select(o => $"{o.Name} = {String(o.Value)}")]
            : [];

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) ? String(value) : null;

    private static string? String(JsonElement value) => value.ValueKind switch {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetDouble().ToString(CultureInfo.InvariantCulture),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",

        _ => throw new ArgumentOutOfRangeException(
            nameof(value), value,
            string.Format(
                CultureInfo.InvariantCulture,
                "Catalog does not support {0} kind.",
                Enum.GetName(value.ValueKind)))
    };
}
