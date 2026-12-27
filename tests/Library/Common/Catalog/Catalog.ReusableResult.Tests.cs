using System.Globalization;
using System.Reflection;

namespace Catalogging;

/// <summary>
/// Catalog reusable result tests asserting that a result a listing marks with
/// <see cref="IndicatorResult.IsReusable"/> is the one <see cref="IReusable.Value"/> returns.
/// </summary>
[TestClass]
public class CatalogReusableResultTests : TestBase
{
    [TestMethod]
    public void CandlestickListings_MarkedReusable_EqualsValue()
    {
        IReadOnlyList<IndicatorListing> listings = Catalog.Get()
            .Where(static l => l.Category == Category.CandlestickPattern)
            .ToList();

        listings.Should().NotBeEmpty();

        List<string> violations = [];

        foreach (IndicatorListing listing in listings)
        {
            IReadOnlyList<CandleResult> results = ListingExecutor.Execute<CandleResult>(Bars, listing);
            results.Should().HaveCount(Bars.Count);

            foreach (string marked in listing.Results.Where(static r => r.IsReusable).Select(static r => r.DataName))
            {
                PropertyInfo? property = typeof(CandleResult).GetProperty(marked);
                property.Should().NotBeNull();

                // double.Equals treats two NaN values as equal
                CandleResult? mismatch = results.FirstOrDefault(r => !r.Value.Equals(
                    property.GetValue(r) is object value
                        ? Convert.ToDouble(value, CultureInfo.InvariantCulture)
                        : double.NaN));

                if (mismatch is not null)
                {
                    violations.Add(
                        $"{CatalogReflection.Describe(listing)}: '{marked}' is {property.GetValue(mismatch)} "
                      + $"at {mismatch.Timestamp:d}, but Value is {mismatch.Value}");
                }
            }
        }

        string.Join(Environment.NewLine, violations).Should().BeEmpty(
            "a caller that chains from the marked result must get the same numbers as Value");
    }
}
