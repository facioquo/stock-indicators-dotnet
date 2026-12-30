namespace Catalogging;

/// <summary>
/// Test class for Bop catalog functionality.
/// </summary>
[TestClass]
public class BopCatalogTests : TestBase
{
    [TestMethod]
    public void BopSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Bop.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Balance of Power (BOP)");
        listing.Uiid.Should().Be("BOP");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToBop");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "smoothPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult bopResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Bop").Subject;
        bopResult.DisplayName.Should().Be("BOP");
        bopResult.IsReusable.Should().Be(true);
    }
}
