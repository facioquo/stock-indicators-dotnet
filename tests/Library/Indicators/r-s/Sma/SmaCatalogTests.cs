namespace Catalogging;

/// <summary>
/// Test class for Sma catalog functionality.
/// </summary>
[TestClass]
public class SmaCatalogTests : TestBase
{
    [TestMethod]
    public void SmaSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Sma.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Simple Moving Average");
        listing.Uiid.Should().Be("SMA");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToSma");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult smaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Sma").Subject;
        smaResult.DisplayName.Should().Be("SMA");
        smaResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void SmaStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Sma.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Simple Moving Average");
        listing.Uiid.Should().Be("SMA");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToSmaHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult smaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Sma").Subject;
        smaResult.DisplayName.Should().Be("SMA");
        smaResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void SmaBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Sma.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Simple Moving Average");
        listing.Uiid.Should().Be("SMA");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToSmaList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult smaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Sma").Subject;
        smaResult.DisplayName.Should().Be("SMA");
        smaResult.IsReusable.Should().Be(true);
    }
}
