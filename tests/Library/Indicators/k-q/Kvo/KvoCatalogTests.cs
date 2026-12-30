namespace Catalogging;

/// <summary>
/// Test class for Kvo catalog functionality.
/// </summary>
[TestClass]
public class KvoCatalogTests : TestBase
{
    [TestMethod]
    public void KvoSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Kvo.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Klinger Volume Oscillator");
        listing.Uiid.Should().Be("KVO");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.VolumeBased);
        listing.MethodName.Should().Be("ToKvo");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult oscillatorResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Oscillator").Subject;
        oscillatorResult.DisplayName.Should().Be("Oscillator");
        oscillatorResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult1.DisplayName.Should().Be("Signal");
        signalResult1.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void KvoStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Kvo.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Klinger Volume Oscillator");
        listing.Uiid.Should().Be("KVO");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.VolumeBased);
        listing.MethodName.Should().Be("ToKvoHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "fastPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "slowPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "signalPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult oscillatorResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Oscillator").Subject;
        oscillatorResult.DisplayName.Should().Be("Oscillator");
        oscillatorResult.IsReusable.Should().Be(true);
        IndicatorResult signalResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Signal").Subject;
        signalResult.DisplayName.Should().Be("Signal");
        signalResult.IsReusable.Should().Be(false);
    }
}
