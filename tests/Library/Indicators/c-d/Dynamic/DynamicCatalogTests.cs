namespace Catalogging;

/// <summary>
/// Test class for Dynamic catalog functionality.
/// </summary>
[TestClass]
public class DynamicCatalogTests : TestBase
{
    [TestMethod]
    public void DynamicSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = MgDynamic.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("McGinley Dynamic");
        listing.Uiid.Should().Be("DYNAMIC");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToDynamic");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "kFactor");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult dynamicResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Dynamic").Subject;
        dynamicResult.DisplayName.Should().Be("McGinley Dynamic");
        dynamicResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void DynamicStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = MgDynamic.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("McGinley Dynamic");
        listing.Uiid.Should().Be("DYNAMIC");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToDynamicHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "kFactor");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult dynamicResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Dynamic").Subject;
        dynamicResult.DisplayName.Should().Be("McGinley Dynamic");
        dynamicResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void DynamicBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = MgDynamic.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("McGinley Dynamic");
        listing.Uiid.Should().Be("DYNAMIC");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.MovingAverage);
        listing.MethodName.Should().Be("ToDynamicList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "kFactor");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult dynamicResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Dynamic").Subject;
        dynamicResult.DisplayName.Should().Be("McGinley Dynamic");
        dynamicResult.IsReusable.Should().Be(true);
    }
}
