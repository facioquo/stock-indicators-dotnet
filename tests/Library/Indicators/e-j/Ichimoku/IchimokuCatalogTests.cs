namespace Catalogging;

/// <summary>
/// Test class for Ichimoku catalog functionality.
/// </summary>
[TestClass]
public class IchimokuCatalogTests : TestBase
{
    [TestMethod]
    public void IchimokuSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Ichimoku.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Ichimoku Cloud");
        listing.Uiid.Should().Be("ICHIMOKU");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToIchimoku");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "tenkanPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "kijunPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "senkouBPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(5);

        IndicatorResult tenkansenResult = listing.Results.Should().ContainSingle(static r => r.DataName == "TenkanSen").Subject;
        tenkansenResult.DisplayName.Should().Be("Tenkan-sen");
        tenkansenResult.IsReusable.Should().Be(false);
        IndicatorResult kijunsenResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "KijunSen").Subject;
        kijunsenResult1.DisplayName.Should().Be("Kijun-sen");
        kijunsenResult1.IsReusable.Should().Be(false);
        IndicatorResult senkouspanaResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "SenkouSpanA").Subject;
        senkouspanaResult2.DisplayName.Should().Be("Senkou Span A");
        senkouspanaResult2.IsReusable.Should().Be(false);
        IndicatorResult senkouspanbResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "SenkouSpanB").Subject;
        senkouspanbResult3.DisplayName.Should().Be("Senkou Span B");
        senkouspanbResult3.IsReusable.Should().Be(false);
        IndicatorResult chikouspanResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "ChikouSpan").Subject;
        chikouspanResult4.DisplayName.Should().Be("Chikou Span");
        chikouspanResult4.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void IchimokuStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Ichimoku.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Ichimoku Cloud");
        listing.Uiid.Should().Be("ICHIMOKU");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToIchimokuHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "tenkanPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "kijunPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "senkouBPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(5);

        IndicatorResult tenkansenResult = listing.Results.Should().ContainSingle(static r => r.DataName == "TenkanSen").Subject;
        tenkansenResult.DisplayName.Should().Be("Tenkan-sen");
        tenkansenResult.IsReusable.Should().Be(false);
        IndicatorResult kijunsenResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "KijunSen").Subject;
        kijunsenResult1.DisplayName.Should().Be("Kijun-sen");
        kijunsenResult1.IsReusable.Should().Be(false);
        IndicatorResult senkouspanaResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "SenkouSpanA").Subject;
        senkouspanaResult2.DisplayName.Should().Be("Senkou Span A");
        senkouspanaResult2.IsReusable.Should().Be(false);
        IndicatorResult senkouspanbResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "SenkouSpanB").Subject;
        senkouspanbResult3.DisplayName.Should().Be("Senkou Span B");
        senkouspanbResult3.IsReusable.Should().Be(false);
        IndicatorResult chikouspanResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "ChikouSpan").Subject;
        chikouspanResult4.DisplayName.Should().Be("Chikou Span");
        chikouspanResult4.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void IchimokuBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Ichimoku.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Ichimoku Cloud");
        listing.Uiid.Should().Be("ICHIMOKU");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToIchimokuList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "tenkanPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "kijunPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "senkouBPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(5);

        IndicatorResult tenkansenResult = listing.Results.Should().ContainSingle(static r => r.DataName == "TenkanSen").Subject;
        tenkansenResult.DisplayName.Should().Be("Tenkan-sen");
        tenkansenResult.IsReusable.Should().Be(false);
        IndicatorResult kijunsenResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "KijunSen").Subject;
        kijunsenResult1.DisplayName.Should().Be("Kijun-sen");
        kijunsenResult1.IsReusable.Should().Be(false);
        IndicatorResult senkouspanaResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "SenkouSpanA").Subject;
        senkouspanaResult2.DisplayName.Should().Be("Senkou Span A");
        senkouspanaResult2.IsReusable.Should().Be(false);
        IndicatorResult senkouspanbResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "SenkouSpanB").Subject;
        senkouspanbResult3.DisplayName.Should().Be("Senkou Span B");
        senkouspanbResult3.IsReusable.Should().Be(false);
        IndicatorResult chikouspanResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "ChikouSpan").Subject;
        chikouspanResult4.DisplayName.Should().Be("Chikou Span");
        chikouspanResult4.IsReusable.Should().Be(false);
    }
}
