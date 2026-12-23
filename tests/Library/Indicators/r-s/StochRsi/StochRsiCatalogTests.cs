namespace Catalogging;

/// <summary>
/// Test class for StochRsi catalog functionality.
/// </summary>
[TestClass]
public class StochRsiCatalogTests : TestBase
{
    [TestMethod]
    public void StochRsiSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = StochRsi.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Stochastic RSI");
        listing.Uiid.Should().Be("STOCH-RSI");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToStochRsi");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(4);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "rsiPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "stochPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "smoothPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult stochrsiResult = listing.Results.Should().ContainSingle(static r => r.DataName == "StochRsi").Subject;
        stochrsiResult.DisplayName.Should().Be("%K");
        stochrsiResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult1.DisplayName.Should().Be("%D");
        signalResult1.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void StochRsiStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = StochRsi.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Stochastic RSI");
        listing.Uiid.Should().Be("STOCH-RSI");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToStochRsiHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(4);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);
    }

    [TestMethod]
    public void StochRsiBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = StochRsi.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Stochastic RSI");
        listing.Uiid.Should().Be("STOCH-RSI");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToStochRsiList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(4);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);
    }
}
