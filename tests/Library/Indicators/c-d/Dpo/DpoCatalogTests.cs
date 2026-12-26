namespace Catalogging;

/// <summary>
/// Test class for Dpo catalog functionality.
/// </summary>
[TestClass]
public class DpoCatalogTests : TestBase
{
    [TestMethod]
    public void DpoSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Dpo.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Detrended Price Oscillator");
        listing.Uiid.Should().Be("DPO");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToDpo");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult dpoResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Dpo").Subject;
        dpoResult.DisplayName.Should().Be("DPO");
        dpoResult.IsReusable.Should().Be(true);
        IndicatorResult smaResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Sma").Subject;
        smaResult1.DisplayName.Should().Be("SMA");
        smaResult1.IsReusable.Should().Be(false);
    }
}
