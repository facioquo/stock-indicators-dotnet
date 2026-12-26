namespace Catalogging;

/// <summary>
/// Test class for UlcerIndex catalog functionality.
/// </summary>
[TestClass]
public class UlcerIndexCatalogTests : TestBase
{
    [TestMethod]
    public void UlcerIndexSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = UlcerIndex.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Ulcer Index");
        listing.Uiid.Should().Be("ULCER");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToUlcerIndex");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult ulcerindexResult = listing.Results.Should().ContainSingle(static r => r.DataName == "UlcerIndex").Subject;
        ulcerindexResult.DisplayName.Should().Be("Ulcer Index");
        ulcerindexResult.IsReusable.Should().Be(true);
    }
}
