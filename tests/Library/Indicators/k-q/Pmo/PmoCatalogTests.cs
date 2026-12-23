namespace Catalogging;

/// <summary>
/// Test class for Pmo catalog functionality.
/// </summary>
[TestClass]
public class PmoCatalogTests : TestBase
{
    [TestMethod]
    public void PmoSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Pmo.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Price Momentum Oscillator");
        listing.Uiid.Should().Be("PMO");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToPmo");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "timePeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "smoothPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult pmoResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Pmo").Subject;
        pmoResult.DisplayName.Should().Be("PMO");
        pmoResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult1.DisplayName.Should().Be("Signal");
        signalResult1.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void PmoBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Pmo.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Price Momentum Oscillator");
        listing.Uiid.Should().Be("PMO");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToPmoList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "timePeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "smoothPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult pmoResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Pmo").Subject;
        pmoResult.DisplayName.Should().Be("PMO");
        pmoResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult1.DisplayName.Should().Be("Signal");
        signalResult1.IsReusable.Should().Be(false);
    }
}
