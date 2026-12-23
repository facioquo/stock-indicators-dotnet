namespace Catalogging;

/// <summary>
/// Test class for Ultimate catalog functionality.
/// </summary>
[TestClass]
public class UltimateCatalogTests : TestBase
{
    [TestMethod]
    public void UltimateSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Ultimate.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Ultimate Oscillator");
        listing.Uiid.Should().Be("UO");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToUltimate");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "shortPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "middlePeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "longPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult ultimateResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Ultimate").Subject;
        ultimateResult.DisplayName.Should().Be("Ultimate Oscillator");
        ultimateResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void UltimateBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Ultimate.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Ultimate Oscillator");
        listing.Uiid.Should().Be("UO");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToUltimateList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult ultimateResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Ultimate").Subject;
        ultimateResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void UltimateStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Ultimate.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Ultimate Oscillator");
        listing.Uiid.Should().Be("UO");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToUltimateHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult ultimateResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Ultimate").Subject;
        ultimateResult.IsReusable.Should().Be(true);
    }
}
