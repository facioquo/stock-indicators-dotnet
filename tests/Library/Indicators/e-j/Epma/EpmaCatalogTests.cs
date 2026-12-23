namespace Catalogging;

/// <summary>
/// Test class for Epma catalog functionality.
/// </summary>
[TestClass]
public class EpmaCatalogTests : TestBase
{
    [TestMethod]
    public void EpmaSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Epma.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Endpoint Moving Average");
        listing.Uiid.Should().Be("EPMA");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToEpma");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult epmaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Epma").Subject;
        epmaResult.DisplayName.Should().Be("EPMA");
        epmaResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void EpmaStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Epma.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Endpoint Moving Average");
        listing.Uiid.Should().Be("EPMA");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToEpmaHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);
    }

    [TestMethod]
    public void EpmaBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Epma.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Endpoint Moving Average");
        listing.Uiid.Should().Be("EPMA");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToEpmaList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);
    }
}
