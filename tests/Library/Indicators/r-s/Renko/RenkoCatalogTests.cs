namespace Catalogging;

/// <summary>
/// Test class for Renko catalog functionality.
/// </summary>
[TestClass]
public class RenkoCatalogTests : TestBase
{
    [TestMethod]
    public void RenkoSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Renko.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Renko Chart");
        listing.Uiid.Should().Be("RENKO");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceTransform);
        listing.MethodName.Should().Be("ToRenko");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "brickSize");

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

    [TestMethod]
    public void RenkoStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Renko.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Renko Chart");
        listing.Uiid.Should().Be("RENKO");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceTransform);
        listing.MethodName.Should().Be("ToRenkoHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "brickSize");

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
