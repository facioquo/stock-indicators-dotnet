using System.Text.Json;

namespace Behavioral;

/// <summary>
/// Groups catalog results by chart pane the way a catalog-driven chart does.
/// </summary>
[TestClass]
public class CatalogChartPaneTests
{
    [TestMethod]
    public void MixedScaleListing_GroupsIntoPanes()
    {
        IndicatorListing? listing = Catalog.Get("BB", Style.Series);
        listing.Should().NotBeNull();

        ILookup<string?, string> panes = listing.Results
            .Where(static r => r.ChartPane is not null)
            .ToLookup(static r => r.ChartPane, static r => r.DataName);

        panes[IndicatorResult.PricePane].Should().BeEquivalentTo("Sma", "UpperBand", "LowerBand");
        panes.Select(static g => g.Key).Should().BeEquivalentTo(IndicatorResult.PricePane, "PercentB", "ZScore", "Width");
    }

    [TestMethod]
    public void JsonExport_NamesPanes()
    {
        IndicatorListing? listing = Catalog.Get("PSAR", Style.Series);
        listing.Should().NotBeNull();

        using JsonDocument json = JsonDocument.Parse(new[] { listing }.ToJson());

        ILookup<string?, JsonElement> panes = json.RootElement[0].GetProperty("results")
            .EnumerateArray()
            .ToLookup(
                static r => r.GetProperty("dataName").GetString(),
                static r => r.GetProperty("chartPane"));

        panes["Sar"].Single().GetString().Should().Be(IndicatorResult.PricePane);
        panes["IsReversal"].Single().ValueKind.Should().Be(JsonValueKind.Null);
    }

    [TestMethod]
    public void BoundedOscillator_ListsItsPaneRangeAndLines()
    {
        IndicatorListing? listing = Catalog.Get("RSI", Style.Stream);
        listing.Should().NotBeNull();

        IndicatorPane pane = listing.Panes.Should().ContainSingle().Subject;
        pane.Name.Should().Be(listing.Results.Single().ChartPane);
        pane.Minimum.Should().Be(0);
        pane.Maximum.Should().Be(100);
        pane.Thresholds.Should().Equal(70, 30);

        IndicatorListing? ema = Catalog.Get("EMA", Style.Series);
        ema.Should().NotBeNull();
        ema.Panes.Should().BeNull();
    }

    [TestMethod]
    public void JsonExport_CarriesPanes()
    {
        IndicatorListing? listing = Catalog.Get("WILLR", Style.Series);
        listing.Should().NotBeNull();

        using JsonDocument json = JsonDocument.Parse(new[] { listing }.ToJson());

        JsonElement pane = json.RootElement[0].GetProperty("panes")[0];

        pane.GetProperty("name").GetString().Should().Be("WilliamsR");
        pane.GetProperty("minimum").GetDouble().Should().Be(-100);
        pane.GetProperty("maximum").GetDouble().Should().Be(0);
        pane.GetProperty("thresholds").EnumerateArray().Select(static t => t.GetDouble())
            .Should().Equal(-20, -80);
    }
}
