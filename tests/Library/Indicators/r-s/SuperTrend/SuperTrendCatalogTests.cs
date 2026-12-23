namespace Catalogging;

/// <summary>
/// Test class for SuperTrend catalog functionality.
/// </summary>
[TestClass]
public class SuperTrendCatalogTests : TestBase
{
    [TestMethod]
    public void SuperTrendSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = SuperTrend.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("SuperTrend");
        listing.Uiid.Should().Be("SUPERTREND");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToSuperTrend");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "multiplier");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult supertrendResult = listing.Results.Should().ContainSingle(static r => r.DataName == "SuperTrend").Subject;
        supertrendResult.DisplayName.Should().Be("SuperTrend");
        supertrendResult.IsReusable.Should().Be(false);
        IndicatorResult upperbandResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperbandResult1.DisplayName.Should().Be("Upper Band");
        upperbandResult1.IsReusable.Should().Be(false);
        IndicatorResult lowerbandResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerbandResult2.DisplayName.Should().Be("Lower Band");
        lowerbandResult2.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void SuperTrendStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = SuperTrend.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("SuperTrend");
        listing.Uiid.Should().Be("SUPERTREND");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToSuperTrendHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "multiplier");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult supertrendResult = listing.Results.Should().ContainSingle(static r => r.DataName == "SuperTrend").Subject;
        supertrendResult.DisplayName.Should().Be("SuperTrend");
        supertrendResult.IsReusable.Should().Be(false);
        IndicatorResult upperbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperbandResult.DisplayName.Should().Be("Upper Band");
        upperbandResult.IsReusable.Should().Be(false);
        IndicatorResult lowerbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerbandResult.DisplayName.Should().Be("Lower Band");
        lowerbandResult.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void SuperTrendBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = SuperTrend.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("SuperTrend");
        listing.Uiid.Should().Be("SUPERTREND");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToSuperTrendList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "multiplier");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult supertrendResult = listing.Results.Should().ContainSingle(static r => r.DataName == "SuperTrend").Subject;
        supertrendResult.DisplayName.Should().Be("SuperTrend");
        supertrendResult.IsReusable.Should().Be(false);
        IndicatorResult upperbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UpperBand").Subject;
        upperbandResult.DisplayName.Should().Be("Upper Band");
        upperbandResult.IsReusable.Should().Be(false);
        IndicatorResult lowerbandResult = listing.Results.Should().ContainSingle(static r => r.DataName == "LowerBand").Subject;
        lowerbandResult.DisplayName.Should().Be("Lower Band");
        lowerbandResult.IsReusable.Should().Be(false);
    }
}
