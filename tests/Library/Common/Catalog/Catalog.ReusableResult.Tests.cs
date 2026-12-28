using System.Globalization;
using System.Reflection;

namespace Catalogging;

/// <summary>
/// Catalog reusable result tests asserting that the result a listing marks with
/// <see cref="IndicatorResult.IsReusable"/> is the one <see cref="IReusable.Value"/> returns,
/// and that a listing marks none when its result record is not <see cref="IReusable"/>.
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

            if (marked.Length != 1)
            {
                violations.Add($"{identity}: marks {marked.Length} results, but {resultType.Name} is IReusable");
                continue;
            }

            PropertyInfo? property = resultType.GetProperty(marked[0]);

            if (property is null)
            {
                continue; // reported by EveryResultDataNameExistsOnResultRecord
            }

            IReadOnlyList<object> results = ListingExecutor.Execute<object>(Bars, listing, SeriesArgs(listing));
            results.Should().NotBeEmpty(identity);

            // double.Equals treats two NaN values as equal
            IReusable? mismatch = results.Cast<IReusable>().FirstOrDefault(r => !r.Value.Equals(
                property.GetValue(r) is object value
                    ? Convert.ToDouble(value, CultureInfo.InvariantCulture)
                    : double.NaN));

            if (mismatch is not null)
            {
                violations.Add(
                    $"{identity}: '{marked[0]}' is {property.GetValue(mismatch)} "
                  + $"at {mismatch.Timestamp:d}, but Value is {mismatch.Value}");
            }
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "a caller that chains from the marked result must get the same numbers as Value");
    }

    // the first series input is the source; any further one is the comparison
    private static Dictionary<string, object> SeriesArgs(IndicatorListing listing)
        => (listing.Parameters ?? [])
            .Where(static p => p.DataType == IndicatorParam.SeriesDataType)
            .Select(static (p, i) => (p.ParameterName, Series: (object)(i == 0 ? Bars : OtherBars)))
            .ToDictionary(static p => p.ParameterName, static p => p.Series, StringComparer.Ordinal);
}
