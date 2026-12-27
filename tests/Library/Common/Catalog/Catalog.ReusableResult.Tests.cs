using System.Globalization;
using System.Reflection;

namespace Catalogging;

/// <summary>
/// Catalog reusable result tests asserting that a listing marks a result with
/// <see cref="IndicatorResult.IsReusable"/> exactly when <see cref="IReusable.Value"/> returns it.
/// </summary>
[TestClass]
public class CatalogReusableResultTests : TestBase
{
    [TestMethod]
    public void EveryListing_MarkedReusable_EqualsValue()
    {
        List<string> violations = [];

        foreach (IndicatorListing listing in Catalog.Get())
        {
            Type? resultType = CatalogReflection.GetOverloads(listing)
                .Select(CatalogReflection.GetResultType)
                .FirstOrDefault(static t => t is not null);

            if (resultType is null)
            {
                continue; // reported by EveryListingBindsToAnIndicatorMethod
            }

            string identity = CatalogReflection.Describe(listing);
            string[] marked = [.. listing.Results.Where(static r => r.IsReusable).Select(static r => r.DataName)];

            if (!resultType.IsAssignableTo(typeof(IReusable)))
            {
                if (marked.Length != 0)
                {
                    violations.Add($"{identity}: marks {string.Join(", ", marked)}, but {resultType.Name} is not IReusable");
                }

                continue;
            }

            IReadOnlyList<object> results = ListingExecutor.Execute<object>(Bars, listing, SeriesArgs(listing));
            results.Should().NotBeEmpty(identity);

            string[] equalToValue = [.. listing.Results
                .Select(static r => r.DataName)
                .Where(name => resultType.GetProperty(name) is PropertyInfo property
                    && results.Cast<IReusable>().All(r => EqualsValue(r, property)))];

            // a listing may leave out the property that Value returns, and then marks none
            if (marked.Length == 0 && equalToValue.Length != 0)
            {
                violations.Add($"{identity}: marks no result, but Value returns {string.Join(" or ", equalToValue)}");
            }

            violations.AddRange(marked
                .Except(equalToValue, StringComparer.Ordinal)
                .Select(name => $"{identity}: marks {name}, but Value returns something else"));
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "a caller that chains from the marked result must get the same numbers as Value");
    }

    // double.Equals treats two NaN values as equal
    private static bool EqualsValue(IReusable result, PropertyInfo property)
    {
        object? value = property.GetValue(result);

        return value is null
            ? double.IsNaN(result.Value)
            : value is not string && result.Value.Equals(Convert.ToDouble(value, CultureInfo.InvariantCulture));
    }

    // the first series input is the source; any further one is the comparison
    private static Dictionary<string, object> SeriesArgs(IndicatorListing listing)
        => (listing.Parameters ?? [])
            .Where(static p => p.DataType == IndicatorParam.SeriesDataType)
            .Select(static (p, i) => (p.ParameterName, Series: (object)(i == 0 ? Bars : OtherBars)))
            .ToDictionary(static p => p.ParameterName, static p => p.Series, StringComparer.Ordinal);
}
