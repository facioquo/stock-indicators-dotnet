namespace Catalogging;

/// <summary>
/// Test class for VolatilityStop catalog functionality.
/// </summary>
[TestClass]
public class VolatilityStopCatalogTests : TestBase
{
    [TestMethod]
    public void VolatilityStopSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = VolatilityStop.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Volatility Stop");
        listing.Uiid.Should().Be("VOL-STOP");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.StopAndReverse);
        listing.MethodName.Should().Be("ToVolatilityStop");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "multiplier");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult sarResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Sar").Subject;
        sarResult.DisplayName.Should().Be("Stop and Reverse");
        sarResult.IsReusable.Should().Be(true);
        IndicatorResult isstopResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "IsStop").Subject;
        isstopResult1.DisplayName.Should().Be("Is Stop");
        isstopResult1.IsReusable.Should().Be(false);
        IndicatorResult upperBandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperBandResult.DisplayName.Should().Be("Upper Band");
        upperBandResult.IsReusable.Should().Be(false);
        IndicatorResult lowerBandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerBandResult.DisplayName.Should().Be("Lower Band");
        lowerBandResult.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void VolatilityStopBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = VolatilityStop.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Volatility Stop");
        listing.Uiid.Should().Be("VOL-STOP");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.StopAndReverse);
        listing.MethodName.Should().Be("ToVolatilityStopList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);
    }

    [TestMethod]
    public void VolatilityStopStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = VolatilityStop.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Volatility Stop");
        listing.Uiid.Should().Be("VOL-STOP");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.StopAndReverse);
        listing.MethodName.Should().Be("ToVolatilityStopHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "multiplier");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult sarResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Sar").Subject;
        sarResult.DisplayName.Should().Be("Stop and Reverse");
        sarResult.IsReusable.Should().Be(true);
        IndicatorResult isStopResult = listing.Results.Should().ContainSingle(static r => r.DataName == "IsStop").Subject;
        isStopResult.DisplayName.Should().Be("Is Stop");
        isStopResult.IsReusable.Should().Be(false);
        IndicatorResult upperBandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperBandResult.DisplayName.Should().Be("Upper Band");
        upperBandResult.IsReusable.Should().Be(false);
        IndicatorResult lowerBandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerBandResult.DisplayName.Should().Be("Lower Band");
        lowerBandResult.IsReusable.Should().Be(false);
    }
}
