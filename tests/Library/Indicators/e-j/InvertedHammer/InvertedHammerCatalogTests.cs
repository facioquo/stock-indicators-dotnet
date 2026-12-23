namespace Catalogging;

/// <summary>
/// Test class for Inverted Hammer catalog functionality.
/// </summary>
[TestClass]
public class InvertedHammerCatalogTests : TestBase
{
    [TestMethod]
    public void InvertedHammerSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = InvertedHammer.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Inverted Hammer");
        listing.Uiid.Should().Be("INVERTED-HAMMER");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.CandlestickPattern);
        listing.MethodName.Should().Be("ToInvertedHammer");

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
    public void InvertedHammerStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = InvertedHammer.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Inverted Hammer");
        listing.Uiid.Should().Be("INVERTED-HAMMER");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.CandlestickPattern);
        listing.MethodName.Should().Be("ToInvertedHammerHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);
    }

    [TestMethod]
    public void InvertedHammerBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = InvertedHammer.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Inverted Hammer");
        listing.Uiid.Should().Be("INVERTED-HAMMER");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.CandlestickPattern);
        listing.MethodName.Should().Be("ToInvertedHammerList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);
    }
}
