namespace Catalogging;

/// <summary>
/// Test class for Macd catalog functionality.
/// </summary>
[TestClass]
public class MacdCatalogTests : TestBase
{
    [TestMethod]
    public void MacdSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Macd.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Moving Average Convergence/Divergence");
        listing.Uiid.Should().Be("MACD");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToMacd");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult macdResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Macd").Subject;
        macdResult.DisplayName.Should().Be("MACD");
        macdResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult1.DisplayName.Should().Be("Signal");
        signalResult1.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void MacdBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Macd.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Moving Average Convergence/Divergence");
        listing.Uiid.Should().Be("MACD");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToMacdList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        IndicatorParam fastPeriodsParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods").Subject;
        fastPeriodsParam.DefaultValue.Should().Be(12);
        IndicatorParam slowPeriodsParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods").Subject;
        slowPeriodsParam.DefaultValue.Should().Be(26);
        IndicatorParam signalPeriodsParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods").Subject;
        signalPeriodsParam.DefaultValue.Should().Be(9);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult macdResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Macd").Subject;
        macdResult.DisplayName.Should().Be("MACD");
        macdResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult.DisplayName.Should().Be("Signal");
        signalResult.IsReusable.Should().Be(false);
        IndicatorResult histogramResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Histogram").Subject;
        histogramResult.DisplayName.Should().Be("Histogram");
        histogramResult.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void MacdStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Macd.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Moving Average Convergence/Divergence");
        listing.Uiid.Should().Be("MACD");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToMacdHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        IndicatorParam fastPeriodsParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods").Subject;
        fastPeriodsParam.DefaultValue.Should().Be(12);
        IndicatorParam slowPeriodsParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods").Subject;
        slowPeriodsParam.DefaultValue.Should().Be(26);
        IndicatorParam signalPeriodsParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods").Subject;
        signalPeriodsParam.DefaultValue.Should().Be(9);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult macdResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Macd").Subject;
        macdResult.DisplayName.Should().Be("MACD");
        macdResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult.DisplayName.Should().Be("Signal");
        signalResult.IsReusable.Should().Be(false);
        IndicatorResult histogramResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Histogram").Subject;
        histogramResult.DisplayName.Should().Be("Histogram");
        histogramResult.IsReusable.Should().Be(false);
    }
}
