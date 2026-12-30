namespace Catalogging;

/// <summary>
/// Test class for StarcBands catalog functionality.
/// </summary>
[TestClass]
public class StarcBandsCatalogTests : TestBase
{
    [TestMethod]
    public void StarcBandsSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = StarcBands.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("STARC Bands");
        listing.Uiid.Should().Be("STARC");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToStarcBands");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "smaPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "multiplier");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "atrPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult upperbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperbandResult.DisplayName.Should().Be("Upper Band");
        upperbandResult.IsReusable.Should().Be(false);
        IndicatorResult centerlineResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Centerline").Subject;
        centerlineResult1.DisplayName.Should().Be("Centerline");
        centerlineResult1.IsReusable.Should().Be(false);
        IndicatorResult lowerbandResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerbandResult2.DisplayName.Should().Be("Lower Band");
        lowerbandResult2.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void StarcBandsBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = StarcBands.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("STARC Bands");
        listing.Uiid.Should().Be("STARC");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToStarcBandsList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);
    }
}
