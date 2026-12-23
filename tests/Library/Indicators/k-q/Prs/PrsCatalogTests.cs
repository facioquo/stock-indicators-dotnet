namespace Catalogging;

/// <summary>
/// Test class for Prs catalog functionality.
/// </summary>
[TestClass]
public class PrsCatalogTests : TestBase
{
    [TestMethod]
    public void PrsSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Prs.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Price Relative Strength");
        listing.Uiid.Should().Be("PRS");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToPrs");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult prsResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Prs").Subject;
        prsResult.DisplayName.Should().Be("PRS");
        prsResult.IsReusable.Should().Be(true);
        IndicatorResult prspercentResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "PrsPercent").Subject;
        prspercentResult1.DisplayName.Should().Be("PRS %");
        prspercentResult1.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void PrsBuffer_InCatalog_ReturnsAllVariants()
        => AssertStyleListing(Prs.BufferListing, Style.Buffer, "ToPrsList");

    [TestMethod]
    public void PrsStream_InCatalog_ReturnsAllVariants()
        => AssertStyleListing(Prs.StreamListing, Style.Stream, "ToPrsHub");

    [TestMethod]
    public void PrsBufferAndStream_ExplicitSources_MatchSeries()
    {
        IReadOnlyList<PrsResult> expected = OtherBars.ToPrs(Bars, 20);

        foreach (Style style in (Style[])[Style.Buffer, Style.Stream])
        {
            IndicatorListing? listing = Catalog.Get("PRS", style);
            listing.Should().NotBeNull();

            listing
                .WithParams(new Dictionary<string, object> {
                    ["sourceEval"] = OtherBars,
                    ["sourceBase"] = Bars
                })
                .FromSource((IEnumerable<IBar>)Bars)
                .Execute<PrsResult>()
                .IsExactly(expected);
        }
    }

    private static void AssertStyleListing(IndicatorListing listing, Style style, string methodName)
    {
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Price Relative Strength");
        listing.Uiid.Should().Be("PRS");
        listing.Style.Should().Be(style);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be(methodName);

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Select(static p => p.ParameterName)
            .Should().Equal("sourceEval", "sourceBase", "lookbackPeriods");
        listing.Results.Select(static r => r.DataName)
            .Should().Equal(nameof(PrsResult.Prs), nameof(PrsResult.PrsPercent));
    }
}
