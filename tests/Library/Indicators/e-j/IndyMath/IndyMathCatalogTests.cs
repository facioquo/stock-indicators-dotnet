using System.Diagnostics.CodeAnalysis;

namespace Catalogging;

/// <summary>
/// Test class for IndyMath catalog functionality.
/// </summary>
[TestClass]
public class IndyMathCatalogTests : TestBase
{
    // single-series operations: ID, name, Series method, parameter
    private static readonly (string Uiid, string Name, string Method, string Parameter)[] SingleSeries = [
        ("PLUS", "Plus Amount", "Plus", "amount"),
        ("MINUS", "Minus Amount", "Minus", "amount"),
        ("TIMES", "Times Factor", "Times", "factor"),
        ("DIVIDED-BY", "Divided By Divisor", "DividedBy", "divisor"),
        ("PLUS-PERCENT", "Plus Percent", "PlusPercent", "percentOffset"),
        ("ROLLING-MAX", "Rolling Max", "RollingMax", "lookbackPeriods"),
        ("ROLLING-MIN", "Rolling Min", "RollingMin", "lookbackPeriods"),
        ("ROLLING-MEDIAN", "Rolling Median", "RollingMedian", "lookbackPeriods")
    ];

    // two-series operations: ID, name, Series method
    private static readonly (string Uiid, string Name, string Method)[] Pairwise = [
        ("PLUS-SERIES", "Plus Series", "Plus"),
        ("MINUS-SERIES", "Minus Series", "Minus"),
        ("TIMES-SERIES", "Times Series", "Times"),
        ("DIVIDED-BY-SERIES", "Divided By Series", "DividedBy"),
        ("MAX-WITH", "Max With Series", "MaxWith"),
        ("MIN-WITH", "Min With Series", "MinWith")
    ];

    [TestMethod]
    public void IndyMathSeries_InCatalog_ReturnsAllVariants()
    {
        foreach ((string uiid, string name, string method, string parameter) in SingleSeries)
        {
            IndicatorListing? listing = Catalog.Get(uiid, Style.Series);

            AssertListing(listing, uiid, name, Style.Series, method);
            listing.Parameters.Should().ContainSingle()
                .Which.ParameterName.Should().Be(parameter);
        }

        foreach ((string uiid, string name, string method) in Pairwise)
        {
            IndicatorListing? listing = Catalog.Get(uiid, Style.Series);

            AssertListing(listing, uiid, name, Style.Series, method);
            listing.Parameters.Should().NotBeNull();
            listing.Parameters.Select(static p => p.ParameterName)
                .Should().Equal("basisSource", "otherSource");
        }
    }

    [TestMethod]
    public void IndyMathBuffer_InCatalog_OnlyRollingWindows()
    {
        foreach ((string uiid, string name, string method, string parameter) in SingleSeries)
        {
            if (!method.StartsWith("Rolling", StringComparison.Ordinal))
            {
                Catalog.Get(uiid, Style.Buffer).Should().BeNull($"{uiid} has no buffer list");
                continue;
            }

            IndicatorListing? listing = Catalog.Get(uiid, Style.Buffer);

            AssertListing(listing, uiid, name, Style.Buffer, $"To{method}List");
            listing.Parameters.Should().ContainSingle()
                .Which.ParameterName.Should().Be(parameter);
        }

        foreach ((string uiid, _, _) in Pairwise)
        {
            Catalog.Get(uiid, Style.Buffer).Should().BeNull($"{uiid} has no buffer list");
        }
    }

    [TestMethod]
    public void IndyMathStream_InCatalog_ReturnsAllVariants()
    {
        foreach ((string uiid, string name, string method, string parameter) in SingleSeries)
        {
            IndicatorListing? listing = Catalog.Get(uiid, Style.Stream);

            AssertListing(listing, uiid, name, Style.Stream, method);
            listing.Parameters.Should().ContainSingle()
                .Which.ParameterName.Should().Be(parameter);
        }

        foreach ((string uiid, string name, string method) in Pairwise)
        {
            IndicatorListing? listing = Catalog.Get(uiid, Style.Stream);

            AssertListing(listing, uiid, name, Style.Stream, method);
            listing.Parameters.Should().NotBeNull();
            listing.Parameters.Select(static p => p.ParameterName)
                .Should().Equal("basisSource", "otherSource");
        }
    }

    [TestMethod]
    public void IndyMathPairwiseSeries_ExplicitSources_MatchesDirectCall()
    {
        IndicatorListing? listing = Catalog.Get("MINUS-SERIES", Style.Series);
        listing.Should().NotBeNull();

        IReadOnlyList<MathResult> viaCatalog = listing
            .WithParamValue("otherSource", OtherBars)
            .FromSource((IEnumerable<IBar>)Bars)
            .Execute<MathResult>();

        viaCatalog.IsExactly(Bars.Minus(OtherBars));
    }

    [TestMethod]
    public void IndyMathPairwiseStream_ExplicitSources_MatchesDirectCall()
    {
        IndicatorListing? listing = Catalog.Get("MINUS-SERIES", Style.Stream);
        listing.Should().NotBeNull();

        IReadOnlyList<MathResult> viaCatalog = listing
            .WithParamValue("otherSource", OtherBars)
            .FromSource((IEnumerable<IBar>)Bars)
            .Execute<MathResult>();

        viaCatalog.IsExactly(Bars.Minus(OtherBars));
    }

    [TestMethod]
    public void IndyMathPairwiseStream_NonBarSeries_Throws()
    {
        IReadOnlyList<IReusable> sma = OtherBars.ToSma(10);

        IndicatorListing? listing = Catalog.Get("MINUS-SERIES", Style.Stream);
        listing.Should().NotBeNull();

        FluentActions.Invoking(() => listing
                .WithParamValue("otherSource", sma)
                .FromSource((IEnumerable<IBar>)Bars)
                .Execute<MathResult>())
            .Should().Throw<ArgumentException>()
            .WithMessage("*'otherSource'*needs bars*")
            .And.ParamName.Should().Be("parameters");
    }

    [TestMethod]
    public void IndyMathScalarSeries_SharedMethodName_BindsScalarOverload()
    {
        // PLUS and PLUS-SERIES both bind "Plus"; the double argument selects the scalar form
        IndicatorListing? listing = Catalog.Get("PLUS", Style.Series);
        listing.Should().NotBeNull();

        IReadOnlyList<MathResult> viaCatalog = listing
            .WithParamValue("amount", 5.0)
            .FromSource((IEnumerable<IBar>)Bars)
            .Execute<MathResult>();

        viaCatalog.IsExactly(Bars.Plus(5));
    }

    private static void AssertListing(
        [NotNull] IndicatorListing? listing, string uiid, string name, Style style, string methodName)
    {
        listing.Should().NotBeNull();
        listing.Name.Should().Be(name);
        listing.Uiid.Should().Be(uiid);
        listing.Style.Should().Be(style);
        listing.Category.Should().Be(Category.PriceTransform);
        listing.MethodName.Should().Be(methodName);

        IndicatorResult result = listing.Results.Should().ContainSingle().Subject;
        result.DataName.Should().Be(nameof(MathResult.Result));
        result.IsReusable.Should().BeTrue();
    }
}
