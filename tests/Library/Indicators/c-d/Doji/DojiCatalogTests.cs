namespace Catalogging;

/// <summary>
/// Test class for Doji catalog functionality.
/// </summary>
[TestClass]
public class DojiCatalogTests : TestBase
{
    [TestMethod]
    public void DojiSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Doji.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Doji");
        listing.Uiid.Should().Be("DOJI");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.CandlestickPattern);
        listing.MethodName.Should().Be("ToDoji");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "maxPriceChangePercent");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult priceResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Price").Subject;
        priceResult.DisplayName.Should().Be("Price");
        priceResult.IsReusable.Should().Be(true);

        IndicatorResult matchResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Match").Subject;
        matchResult.DisplayName.Should().Be("Match");
        matchResult.IsReusable.Should().Be(false);
    }
}
