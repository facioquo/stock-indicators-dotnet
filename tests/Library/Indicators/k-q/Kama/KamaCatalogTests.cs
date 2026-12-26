namespace Catalogging;

/// <summary>
/// Test class for Kama catalog functionality.
/// </summary>
[TestClass]
public class KamaCatalogTests : TestBase
{
    [TestMethod]
    public void KamaSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Kama.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Kaufman's Adaptive Moving Average");
        listing.Uiid.Should().Be("KAMA");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToKama");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "erPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult erResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Er").Subject;
        erResult.DisplayName.Should().Be("ER");
        erResult.IsReusable.Should().Be(false);
        IndicatorResult kamaResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Kama").Subject;
        kamaResult1.DisplayName.Should().Be("KAMA");
        kamaResult1.IsReusable.Should().Be(true);
    }
}
