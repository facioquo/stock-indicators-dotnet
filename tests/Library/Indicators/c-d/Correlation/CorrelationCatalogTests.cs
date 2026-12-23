namespace Catalogging;

/// <summary>
/// Test class for Correlation catalog functionality.
/// </summary>
[TestClass]
public class CorrelationCatalogTests : TestBase
{
    [TestMethod]
    public void CorrelationSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Correlation.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Correlation Coefficient");
        listing.Uiid.Should().Be("CORR");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be("ToCorrelation");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(3);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(5);

        IndicatorResult varianceaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "VarianceA").Subject;
        varianceaResult.DisplayName.Should().Be("Variance A");
        varianceaResult.IsReusable.Should().Be(false);
        IndicatorResult variancebResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "VarianceB").Subject;
        variancebResult1.DisplayName.Should().Be("Variance B");
        variancebResult1.IsReusable.Should().Be(false);
        IndicatorResult covarianceResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "Covariance").Subject;
        covarianceResult2.DisplayName.Should().Be("Covariance");
        covarianceResult2.IsReusable.Should().Be(false);
        IndicatorResult correlationResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "Correlation").Subject;
        correlationResult3.DisplayName.Should().Be("Correlation");
        correlationResult3.IsReusable.Should().Be(true);
        IndicatorResult rsquaredResult4 = listing.Results.Should().ContainSingle(static r => r.DataName == "RSquared").Subject;
        rsquaredResult4.DisplayName.Should().Be("R-squared");
        rsquaredResult4.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void CorrelationBuffer_InCatalog_ReturnsAllVariants()
        => AssertStyleListing(Correlation.BufferListing, Style.Buffer, "ToCorrelationList");

    [TestMethod]
    public void CorrelationStream_InCatalog_ReturnsAllVariants()
        => AssertStyleListing(Correlation.StreamListing, Style.Stream, "ToCorrelationHub");

    [TestMethod]
    public void CorrelationBufferAndStream_ExplicitSources_MatchSeries()
    {
        IReadOnlyList<CorrResult> expected = OtherBars.ToCorrelation(Bars, 20);

        foreach (Style style in (Style[])[Style.Buffer, Style.Stream])
        {
            IndicatorListing? listing = Catalog.Get("CORR", style);
            listing.Should().NotBeNull();

            listing
                .WithParams(new Dictionary<string, object> {
                    ["sourceA"] = OtherBars,
                    ["sourceB"] = Bars
                })
                .FromSource((IEnumerable<IBar>)Bars)
                .Execute<CorrResult>()
                .IsExactly(expected);
        }
    }

    private static void AssertStyleListing(IndicatorListing listing, Style style, string methodName)
    {
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Correlation Coefficient");
        listing.Uiid.Should().Be("CORR");
        listing.Style.Should().Be(style);
        listing.Category.Should().Be(Category.PriceCharacteristic);
        listing.MethodName.Should().Be(methodName);

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Select(static p => p.ParameterName)
            .Should().Equal("sourceA", "sourceB", "lookbackPeriods");
        listing.Results.Select(static r => r.DataName)
            .Should().Equal(
                nameof(CorrResult.VarianceA), nameof(CorrResult.VarianceB), nameof(CorrResult.Covariance),
                nameof(CorrResult.Correlation), nameof(CorrResult.RSquared));
    }
}
