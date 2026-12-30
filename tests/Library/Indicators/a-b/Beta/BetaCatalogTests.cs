namespace Catalogging;

/// <summary>
/// Test class for Beta catalog functionality.
/// </summary>
[TestClass]
public class BetaCatalogTests : TestBase
{
    [TestMethod]
    public void BetaSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Beta.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Beta Coefficient");
        listing.Uiid.Should().Be("BETA");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToBeta");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(4);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(7);

        IndicatorResult betaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Beta").Subject;
        betaResult.DisplayName.Should().Be("Beta");
        betaResult.IsReusable.Should().Be(true);
        IndicatorResult betaupResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "BetaUp").Subject;
        betaupResult1.DisplayName.Should().Be("Beta Up");
        betaupResult1.IsReusable.Should().Be(false);
        IndicatorResult betadownResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "BetaDown").Subject;
        betadownResult2.DisplayName.Should().Be("Beta Down");
        betadownResult2.IsReusable.Should().Be(false);
        IndicatorResult ratioResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "Ratio").Subject;
        ratioResult3.DisplayName.Should().Be("Ratio");
        ratioResult3.IsReusable.Should().Be(false);
        IndicatorResult convexityResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "Convexity").Subject;
        convexityResult4.DisplayName.Should().Be("Convexity");
        convexityResult4.IsReusable.Should().Be(false);
        IndicatorResult returnsevalResult5 = listing.Results.Should().ContainSingle(static r => r.DataName == "ReturnsEval").Subject;
        returnsevalResult5.DisplayName.Should().Be("Evaluated Returns");
        returnsevalResult5.IsReusable.Should().Be(false);
        IndicatorResult returnsmrktResult6 = listing.Results.Should().ContainSingle(static r => r.DataName == "ReturnsMrkt").Subject;
        returnsmrktResult6.DisplayName.Should().Be("Market Returns");
        returnsmrktResult6.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void BetaBuffer_InCatalog_ReturnsAllVariants()
        => AssertStyleListing(Beta.BufferListing, Style.Buffer, "ToBetaList");

    [TestMethod]
    public void BetaStream_InCatalog_ReturnsAllVariants()
        => AssertStyleListing(Beta.StreamListing, Style.Stream, "ToBetaHub");

    [TestMethod]
    public void BetaBufferAndStream_ExplicitSources_MatchSeries()
    {
        IReadOnlyList<BetaResult> expected = OtherBars.ToBeta(Bars, 50, BetaType.All);

        foreach (Style style in (Style[])[Style.Buffer, Style.Stream])
        {
            IndicatorListing? listing = Catalog.Get("BETA", style);
            listing.Should().NotBeNull();

            listing
                .WithParams(new Dictionary<string, object> {
                    ["sourceEval"] = OtherBars,
                    ["sourceMrkt"] = Bars,
                    ["type"] = BetaType.All
                })
                .FromSource((IEnumerable<IBar>)Bars)
                .Execute<BetaResult>()
                .IsExactly(expected);
        }
    }

    private static void AssertStyleListing(IndicatorListing listing, Style style, string methodName)
    {
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Beta Coefficient");
        listing.Uiid.Should().Be("BETA");
        listing.Style.Should().Be(style);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be(methodName);

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Select(static p => p.ParameterName)
            .Should().Equal("sourceEval", "sourceMrkt", "lookbackPeriods", "type");
        listing.Results.Select(static r => r.DataName)
            .Should().Equal(
                nameof(BetaResult.Beta), nameof(BetaResult.BetaUp), nameof(BetaResult.BetaDown),
                nameof(BetaResult.Ratio), nameof(BetaResult.Convexity),
                nameof(BetaResult.ReturnsEval), nameof(BetaResult.ReturnsMrkt));
    }
}
