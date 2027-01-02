namespace StaticSeries;

[TestClass]
public class CciSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<CciResult> sut = Bars
            .ToCci();

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Cci != null).Should().HaveCount(483);

        // sample value
        CciResult r = sut[501];
        r.Cci.Should().BeApproximately(-52.9946, Money4);
    }

    [TestMethod]
    public void ChainFromResults_ToSma_ReturnsExpectedResult()
    {
        IReadOnlyList<SmaResult> sut = Bars
            .ToCci()
            .ToSma(10);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Sma != null).Should().HaveCount(474);
    }

    [TestMethod]
    public void EqualTypicalPrices_WithUnequalBars_ReturnsNull()
    {
        // equal in decimal, but not when calculated in double
        IReadOnlyList<Bar> bars = [.. Bars.Select(static (b, i) => i % 2 == 0
            ? b with { High = 90.60m, Low = 89.25m, Close = 89.82m }
            : b with { High = 90.70m, Low = 89.23m, Close = 89.74m })];

        IReadOnlyList<CciResult> sut = bars.ToCci(20);

        sut.Should().OnlyContain(static x => x.Cci == null);

        bars.ToCciList(20).IsExactly(sut);
        bars.ToCciHub(20).Results.IsExactly(sut);
    }

    [TestMethod]
    public void EqualPrices_WithDecimalPlaces_TieAsWholeNumbersDo()
    {
        // doubles hold whole prices and their sums exactly, and the scale of prices doesn't change CCI
        IReadOnlyList<CciResult> whole = LongestBars
            .Select(static b => b with { High = b.High * 10000, Low = b.Low * 10000, Close = b.Close * 10000 })
            .ToList()
            .ToCci(2);

        IReadOnlyList<CciResult> sut = LongestBars.ToCci(2);

        for (int i = 0; i < sut.Count; i++)
        {
            sut[i].Cci.Should().BeApproximately(whole[i].Cci, Money8);
        }

        LongestBars.ToCciList(2).IsExactly(sut);
        LongestBars.ToCciHub(2).Results.IsExactly(sut);
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<CciResult> r = BadBars
            .ToCci(15);

        r.Should().HaveCount(502);
        r.Where(static x => x.Cci is double.NaN).Should().BeEmpty();
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<CciResult> r0 = Nobars
            .ToCci();

        r0.Should().BeEmpty();

        IReadOnlyList<CciResult> r1 = Onebar
            .ToCci();

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Removed_WithWarmupPeriods_TruncatesResults()
    {
        IReadOnlyList<CciResult> sut = Bars
            .ToCci()
            .RemoveWarmupPeriods();

        // assertions
        sut.Should().HaveCount(502 - 19);

        CciResult last = sut[^1];
        last.Cci.Should().BeApproximately(-52.9946, Money4);
    }

    /// <summary>
    /// bad lookback period
    /// </summary>
    [TestMethod]
    public void Exceptions_InvalidLookback_ThrowsArgumentOutOfRangeException()
        => FluentActions
            .Invoking(static () => Bars.ToCci(0))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>();
}
