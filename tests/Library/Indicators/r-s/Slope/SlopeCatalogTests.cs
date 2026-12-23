namespace Catalogging;

/// <summary>
/// Test class for Slope catalog functionality.
/// </summary>
[TestClass]
public class SlopeCatalogTests : TestBase
{
    [TestMethod]
    public void SlopeSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Slope.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Slope and Linear Regression");
        listing.Uiid.Should().Be("SLOPE");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToSlope");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(5);

        IndicatorResult slopeResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Slope").Subject;
        slopeResult.DisplayName.Should().Be("Slope");
        slopeResult.IsReusable.Should().Be(true);
        IndicatorResult interceptResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Intercept").Subject;
        interceptResult1.DisplayName.Should().Be("Intercept");
        interceptResult1.IsReusable.Should().Be(false);
        IndicatorResult stddevResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "StdDev").Subject;
        stddevResult2.DisplayName.Should().Be("Standard Deviation");
        stddevResult2.IsReusable.Should().Be(false);
        IndicatorResult rsquaredResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "RSquared").Subject;
        rsquaredResult3.DisplayName.Should().Be("R-squared");
        rsquaredResult3.IsReusable.Should().Be(false);
        IndicatorResult lineResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "Line").Subject;
        lineResult4.DisplayName.Should().Be("Line");
        lineResult4.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void SlopeStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Slope.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Slope and Linear Regression");
        listing.Uiid.Should().Be("SLOPE");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToSlopeHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(5);

        IndicatorResult slopeResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Slope").Subject;
        slopeResult.DisplayName.Should().Be("Slope");
        slopeResult.IsReusable.Should().Be(true);
        IndicatorResult interceptResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Intercept").Subject;
        interceptResult1.DisplayName.Should().Be("Intercept");
        interceptResult1.IsReusable.Should().Be(false);
        IndicatorResult stddevResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "StdDev").Subject;
        stddevResult2.DisplayName.Should().Be("Standard Deviation");
        stddevResult2.IsReusable.Should().Be(false);
        IndicatorResult rsquaredResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "RSquared").Subject;
        rsquaredResult3.DisplayName.Should().Be("R-squared");
        rsquaredResult3.IsReusable.Should().Be(false);
        IndicatorResult lineResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "Line").Subject;
        lineResult4.DisplayName.Should().Be("Line");
        lineResult4.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void SlopeBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Slope.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Slope and Linear Regression");
        listing.Uiid.Should().Be("SLOPE");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToSlopeList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(5);

        IndicatorResult slopeResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Slope").Subject;
        slopeResult.DisplayName.Should().Be("Slope");
        slopeResult.IsReusable.Should().Be(true);
        IndicatorResult interceptResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Intercept").Subject;
        interceptResult1.DisplayName.Should().Be("Intercept");
        interceptResult1.IsReusable.Should().Be(false);
        IndicatorResult stddevResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "StdDev").Subject;
        stddevResult2.DisplayName.Should().Be("Standard Deviation");
        stddevResult2.IsReusable.Should().Be(false);
        IndicatorResult rsquaredResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "RSquared").Subject;
        rsquaredResult3.DisplayName.Should().Be("R-squared");
        rsquaredResult3.IsReusable.Should().Be(false);
        IndicatorResult lineResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "Line").Subject;
        lineResult4.DisplayName.Should().Be("Line");
        lineResult4.IsReusable.Should().Be(false);
    }
}
