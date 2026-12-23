namespace Catalogging;

/// <summary>
/// Test class for Awesome catalog functionality.
/// </summary>
[TestClass]
public class AwesomeCatalogTests : TestBase
{
    [TestMethod]
    public void AwesomeSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Awesome.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Awesome Oscillator");
        listing.Uiid.Should().Be("AWESOME");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToAwesome");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult oscillatorResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Oscillator").Subject;
        oscillatorResult.DisplayName.Should().Be("Oscillator");
        oscillatorResult.IsReusable.Should().Be(true);
        IndicatorResult normalizedResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Normalized").Subject;
        normalizedResult1.DisplayName.Should().Be("Normalized");
        normalizedResult1.IsReusable.Should().Be(false);
    }
}
