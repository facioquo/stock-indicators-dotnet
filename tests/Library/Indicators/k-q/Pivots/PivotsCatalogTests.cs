namespace Catalogging;

/// <summary>
/// Test class for Pivots catalog functionality.
/// </summary>
[TestClass]
public class PivotsCatalogTests : TestBase
{
    [TestMethod]
    public void PivotsSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Pivots.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Pivots");
        listing.Uiid.Should().Be("PIVOTS");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PricePattern);
        listing.MethodName.Should().Be("ToPivots");

        listing.Parameters.Should().HaveCount(4);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "leftSpan");

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "rightSpan");

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "maxTrendPeriods");

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "endType");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(6);

        IndicatorResult highPointResult = listing.Results.Should().ContainSingle(static r => r.DataName == "HighPoint").Subject;
        highPointResult.DisplayName.Should().Be("High Point");
        highPointResult.IsReusable.Should().Be(false);

        IndicatorResult lowPointResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowPoint").Subject;
        lowPointResult.DisplayName.Should().Be("Low Point");
        lowPointResult.IsReusable.Should().Be(false);

        IndicatorResult highLineResult = listing.Results.Should().ContainSingle(static r => r.DataName == "HighLine").Subject;
        highLineResult.DisplayName.Should().Be("High Line");
        highLineResult.IsReusable.Should().Be(false);

        IndicatorResult lowLineResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowLine").Subject;
        lowLineResult.DisplayName.Should().Be("Low Line");
        lowLineResult.IsReusable.Should().Be(false);

        IndicatorResult highTrendResult = listing.Results.Should().ContainSingle(static r => r.DataName == "HighTrend").Subject;
        highTrendResult.DisplayName.Should().Be("High Trend");
        highTrendResult.IsReusable.Should().Be(false);

        IndicatorResult lowTrendResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowTrend").Subject;
        lowTrendResult.DisplayName.Should().Be("Low Trend");
        lowTrendResult.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void PivotsBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Pivots.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Pivots");
        listing.Uiid.Should().Be("PIVOTS");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PricePattern);
        listing.MethodName.Should().Be("ToPivotsList");

        listing.Parameters.Should().HaveCount(4);
        listing.Results.Should().HaveCount(6);
    }

    [TestMethod]
    public void PivotsStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Pivots.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Pivots");
        listing.Uiid.Should().Be("PIVOTS");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PricePattern);
        listing.MethodName.Should().Be("ToPivotsHub");

        listing.Parameters.Should().HaveCount(4);
        listing.Results.Should().HaveCount(6);
    }
}
