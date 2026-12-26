namespace Catalogging;

/// <summary>
/// Test class for Pvo catalog functionality.
/// </summary>
[TestClass]
public class PvoCatalogTests : TestBase
{
    [TestMethod]
    public void PvoSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Pvo.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Percentage Volume Oscillator");
        listing.Uiid.Should().Be("PVO");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.VolumeBased);
        listing.MethodName.Should().Be("ToPvo");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult pvoResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Pvo").Subject;
        pvoResult.DisplayName.Should().Be("PVO");
        pvoResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult1.DisplayName.Should().Be("Signal");
        signalResult1.IsReusable.Should().Be(false);
        IndicatorResult histogramResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "Histogram").Subject;
        histogramResult2.DisplayName.Should().Be("Histogram");
        histogramResult2.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void PvoBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Pvo.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Percentage Volume Oscillator");
        listing.Uiid.Should().Be("PVO");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.VolumeBased);
        listing.MethodName.Should().Be("ToPvoList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult pvoResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Pvo").Subject;
        pvoResult.DisplayName.Should().Be("PVO");
        pvoResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult1.DisplayName.Should().Be("Signal");
        signalResult1.IsReusable.Should().Be(false);
        IndicatorResult histogramResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "Histogram").Subject;
        histogramResult2.DisplayName.Should().Be("Histogram");
        histogramResult2.IsReusable.Should().Be(false);
    }
}
