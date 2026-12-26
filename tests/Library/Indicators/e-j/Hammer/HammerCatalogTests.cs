namespace Catalogging;

/// <summary>
/// Test class for Hammer catalog functionality.
/// </summary>
[TestClass]
public class HammerCatalogTests : TestBase
{
    [TestMethod]
    public void HammerSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Hammer.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Hammer");
        listing.Uiid.Should().Be("HAMMER");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.CandlestickPattern);
        listing.MethodName.Should().Be("ToHammer");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        IndicatorParam minWickRatioParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "minWickRatio").Subject;
        minWickRatioParam.DefaultValue.Should().Be(2.0);
        minWickRatioParam.Minimum.Should().Be(2);
        minWickRatioParam.Maximum.Should().Be(5);

        IndicatorParam maxOppositeWickPercentParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "maxOppositeWickPercent").Subject;
        maxOppositeWickPercentParam.DefaultValue.Should().Be(10.0);
        maxOppositeWickPercentParam.Minimum.Should().Be(0);
        maxOppositeWickPercentParam.Maximum.Should().Be(20);

        IndicatorParam trendPeriodsParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "trendPeriods").Subject;
        trendPeriodsParam.DefaultValue.Should().Be(10);
        trendPeriodsParam.Minimum.Should().Be(2);
        trendPeriodsParam.Maximum.Should().Be(250);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult matchResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Match").Subject;
        matchResult.DisplayName.Should().Be("Match");
        matchResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void HammerStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Hammer.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Hammer");
        listing.Uiid.Should().Be("HAMMER");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.CandlestickPattern);
        listing.MethodName.Should().Be("ToHammerHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);
    }

    [TestMethod]
    public void HammerBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Hammer.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Hammer");
        listing.Uiid.Should().Be("HAMMER");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.CandlestickPattern);
        listing.MethodName.Should().Be("ToHammerList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);
    }
}
