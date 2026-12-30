namespace Catalogging;

/// <summary>
/// Test class for Donchian catalog functionality.
/// </summary>
[TestClass]
public class DonchianCatalogTests : TestBase
{
    [TestMethod]
    public void DonchianSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Donchian.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Donchian Channels");
        listing.Uiid.Should().Be("DONCHIAN");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToDonchian");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        IndicatorParam lookback = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods").Subject;
        lookback.Maximum.Should().Be(500);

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
    public void DonchianStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Donchian.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Donchian Channels");
        listing.Uiid.Should().Be("DONCHIAN");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToDonchianHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult upperbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperbandResult.DisplayName.Should().Be("Upper Band");
        upperbandResult.IsReusable.Should().Be(false);
        IndicatorResult centerlineResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Centerline").Subject;
        centerlineResult.DisplayName.Should().Be("Centerline");
        centerlineResult.IsReusable.Should().Be(false);
        IndicatorResult lowerbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerbandResult.DisplayName.Should().Be("Lower Band");
        lowerbandResult.IsReusable.Should().Be(false);
        IndicatorResult widthResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Width").Subject;
        widthResult.DisplayName.Should().Be("Width");
        widthResult.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void DonchianBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Donchian.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Donchian Channels");
        listing.Uiid.Should().Be("DONCHIAN");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToDonchianList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult upperbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperbandResult.DisplayName.Should().Be("Upper Band");
        upperbandResult.IsReusable.Should().Be(false);
        IndicatorResult centerlineResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Centerline").Subject;
        centerlineResult.DisplayName.Should().Be("Centerline");
        centerlineResult.IsReusable.Should().Be(false);
        IndicatorResult lowerbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerbandResult.DisplayName.Should().Be("Lower Band");
        lowerbandResult.IsReusable.Should().Be(false);
        IndicatorResult widthResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Width").Subject;
        widthResult.DisplayName.Should().Be("Width");
        widthResult.IsReusable.Should().Be(false);
    }
}
