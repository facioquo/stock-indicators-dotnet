namespace Catalogging;

/// <summary>
/// Test class for Vwma catalog functionality.
/// </summary>
[TestClass]
public class VwmaCatalogTests : TestBase
{
    [TestMethod]
    public void OriginalSignatures_AreAvailableToCompiledCallers()
    {
        // Calls compiled before CandlePart was added still bind to these exact signatures.
        Type[] barsAndLookback = [typeof(IReadOnlyList<IBar>), typeof(int)];
        typeof(Vwma).GetMethod(nameof(Vwma.ToVwma), barsAndLookback)
            .Should().NotBeNull();
        typeof(Vwma).GetMethod(nameof(Vwma.ToVwmaList), barsAndLookback)
            .Should().NotBeNull();
        typeof(Vwma).GetMethod(nameof(Vwma.ToVwmaHub), [typeof(IBarProvider<IBar>), typeof(int)])
            .Should().NotBeNull();
        typeof(VwmaList).GetConstructor([typeof(int)])
            .Should().NotBeNull();
        typeof(VwmaList).GetConstructor([typeof(int), typeof(IReadOnlyList<IBar>)])
            .Should().NotBeNull();
    }

    [TestMethod]
    public void VwmaSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Vwma.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Volume Weighted Moving Average");
        listing.Uiid.Should().Be("VWMA");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToVwma");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        IndicatorParam lookbackPeriodsParam = listing.Parameters.SingleOrDefault(static p => p.ParameterName == "lookbackPeriods");
        lookbackPeriodsParam.Should().NotBeNull();

        listing.Parameters.Single(static p => p.ParameterName == "candlePart")
            .EnumOptions.Should().NotContainKey((int)CandlePart.Volume);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult vwmaResult = listing.Results.SingleOrDefault(static r => r.DataName == "Vwma");
        vwmaResult.Should().NotBeNull();
        vwmaResult?.DisplayName.Should().Be("VWMA");
        vwmaResult.IsReusable.Should().Be(true);
    }
}
