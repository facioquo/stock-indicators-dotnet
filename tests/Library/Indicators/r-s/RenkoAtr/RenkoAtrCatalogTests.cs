namespace Catalogging;

/// <summary>
/// Test class for RenkoAtr catalog functionality.
/// </summary>
[TestClass]
public class RenkoAtrCatalogTests : TestBase
{
    [TestMethod]
    public void RenkoAtrSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = RenkoAtr.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Renko (ATR)");
        listing.Uiid.Should().Be("RENKO-ATR");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceTransform);
        listing.MethodName.Should().Be("ToRenkoAtr");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "atrPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(6);

        IndicatorResult openResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Open").Subject;
        openResult.DisplayName.Should().Be("Open");
        openResult.IsReusable.Should().Be(false);
        IndicatorResult highResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "High").Subject;
        highResult1.DisplayName.Should().Be("High");
        highResult1.IsReusable.Should().Be(false);
        IndicatorResult lowResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "Low").Subject;
        lowResult2.DisplayName.Should().Be("Low");
        lowResult2.IsReusable.Should().Be(false);
        IndicatorResult closeResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "Close").Subject;
        closeResult3.DisplayName.Should().Be("Close");
        closeResult3.IsReusable.Should().Be(true);
        IndicatorResult volumeResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "Volume").Subject;
        volumeResult4.DisplayName.Should().Be("Volume");
        volumeResult4.IsReusable.Should().Be(false);
        IndicatorResult isupResult5 = listing.Results.Should().ContainSingle(static r => r.DataName == "IsUp").Subject;
        isupResult5.DisplayName.Should().Be("Is Up");
        isupResult5.IsReusable.Should().Be(false);
    }
}
