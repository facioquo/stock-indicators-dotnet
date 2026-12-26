namespace Catalogging;

/// <summary>
/// Test class for Mfi catalog functionality.
/// </summary>
[TestClass]
public class MfiCatalogTests : TestBase
{
    [TestMethod]
    public void MfiSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Mfi.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Money Flow Index (MFI)");
        listing.Uiid.Should().Be("MFI");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.VolumeBased);
        listing.MethodName.Should().Be("ToMfi");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult mfiResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Mfi").Subject;
        mfiResult.DisplayName.Should().Be("MFI");
        mfiResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void MfiStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Mfi.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Money Flow Index (MFI)");
        listing.Uiid.Should().Be("MFI");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.VolumeBased);
        listing.MethodName.Should().Be("ToMfiHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult mfiResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Mfi").Subject;
        mfiResult.DisplayName.Should().Be("MFI");
        mfiResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void MfiBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Mfi.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Money Flow Index (MFI)");
        listing.Uiid.Should().Be("MFI");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.VolumeBased);
        listing.MethodName.Should().Be("ToMfiList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult mfiResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Mfi").Subject;
        mfiResult.DisplayName.Should().Be("MFI");
        mfiResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void MfiSeries_FromCatalog_MatchesDirectCall()
    {
        // Arrange
        IReadOnlyList<Bar> bars = Bars;
        IndicatorListing listing = Mfi.SeriesListing;

        // Get default parameter value from catalog
        IndicatorParam lookbackParam = listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods").Subject;
        int lookbackValue = lookbackParam.DefaultValue.Should().BeOfType<int>().Subject;

        // Act - Call using catalog metadata (via ListingExecutor)
        IReadOnlyList<MfiResult> catalogResults = ListingExecutor.Execute<MfiResult>(bars, listing);

        // Act - Direct call
        IReadOnlyList<MfiResult> directResults = bars.ToMfi(lookbackValue);

        // Assert - Results should be identical
        catalogResults.IsExactly(directResults);
    }
}
