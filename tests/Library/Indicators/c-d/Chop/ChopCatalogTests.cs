namespace Catalogging;

/// <summary>
/// Test class for Chop catalog functionality.
/// </summary>
[TestClass]
public class ChopCatalogTests : TestBase
{
    [TestMethod]
    public void ChopSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Chop.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Choppiness Index");
        listing.Uiid.Should().Be("CHOP");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToChop");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult chopResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Chop").Subject;
        chopResult.DisplayName.Should().Be("CHOP");
        chopResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void ChopStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Chop.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Choppiness Index");
        listing.Uiid.Should().Be("CHOP");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToChopHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult chopResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Chop").Subject;
        chopResult.DisplayName.Should().Be("CHOP");
        chopResult.IsReusable.Should().Be(true);
    }
}
