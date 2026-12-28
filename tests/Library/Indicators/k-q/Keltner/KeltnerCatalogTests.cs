namespace Catalogging;

/// <summary>
/// Test class for Keltner catalog functionality.
/// </summary>
[TestClass]
public class KeltnerCatalogTests : TestBase
{
    [TestMethod]
    public void KeltnerSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Keltner.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Keltner Channels");
        listing.Uiid.Should().Be("KELTNER");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToKeltner");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "emaPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "multiplier");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "atrPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult upperbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperbandResult.DisplayName.Should().Be("Upper Band");
        upperbandResult.IsReusable.Should().Be(false);
        IndicatorResult centerlineResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Centerline").Subject;
        centerlineResult1.DisplayName.Should().Be("Centerline");
        centerlineResult1.IsReusable.Should().Be(false);
        IndicatorResult lowerbandResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerbandResult2.DisplayName.Should().Be("Lower Band");
        lowerbandResult2.IsReusable.Should().Be(false);
        IndicatorResult widthResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "Width").Subject;
        widthResult3.DisplayName.Should().Be("Width");
        widthResult3.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void KeltnerStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Keltner.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Keltner Channels");
        listing.Uiid.Should().Be("KELTNER");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToKeltnerHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "emaPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "multiplier");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "atrPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult upperbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperbandResult.DisplayName.Should().Be("Upper Band");
        upperbandResult.IsReusable.Should().Be(false);
        IndicatorResult centerlineResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Centerline").Subject;
        centerlineResult1.DisplayName.Should().Be("Centerline");
        centerlineResult1.IsReusable.Should().Be(false);
        IndicatorResult lowerbandResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerbandResult2.DisplayName.Should().Be("Lower Band");
        lowerbandResult2.IsReusable.Should().Be(false);
        IndicatorResult widthResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "Width").Subject;
        widthResult3.DisplayName.Should().Be("Width");
        widthResult3.IsReusable.Should().Be(false);
    }
}
