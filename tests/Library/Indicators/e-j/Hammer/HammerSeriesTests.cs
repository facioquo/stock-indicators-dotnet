namespace StaticSeries;

[TestClass]
public class HammerSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<CandleResult> sut = Bars
            .ToHammer();

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Match == Match.BullSignal).Should().HaveCount(4);
        sut.Where(static x => x.Match == Match.BullConfirmed).Should().HaveCount(1);
        sut.Where(static x => x.Match == Match.BearSignal).Should().HaveCount(17);
        sut.Where(static x => x.Match == Match.BearConfirmed).Should().HaveCount(7);

        // sample values
        CandleResult r9 = sut[9];
        r9.Price.Should().BeNull();
        r9.Match.Should().Be(Match.None);

        CandleResult r10 = sut[10];
        r10.Price.Should().Be(214.22m);
        r10.Match.Should().Be(Match.BearSignal);

        CandleResult r11 = sut[11];
        r11.Price.Should().Be(213.43m);
        r11.Match.Should().Be(Match.BearConfirmed);

        CandleResult r12 = sut[12];
        r12.Price.Should().BeNull();
        ((int)r12.Match).Should().Be(0);

        CandleResult r47 = sut[47];
        r47.Price.Should().Be(224.67m);
        r47.Match.Should().Be(Match.BearSignal);

        CandleResult r48 = sut[48];
        r48.Price.Should().Be(223.81m);
        r48.Match.Should().Be(Match.BearConfirmed);

        CandleResult r68 = sut[68];
        r68.Price.Should().Be(223.04m);
        r68.Match.Should().Be(Match.BullSignal);

        CandleResult r69 = sut[69];
        r69.Price.Should().BeNull();
        r69.Match.Should().Be(Match.None);

        CandleResult r296 = sut[296];
        r296.Price.Should().Be(263.99m);
        r296.Match.Should().Be(Match.BearSignal);

        CandleResult r407 = sut[407];
        r407.Price.Should().Be(273.70m);
        r407.Match.Should().Be(Match.BullSignal);

        CandleResult r408 = sut[408];
        r408.Price.Should().Be(275.91m);
        r408.Match.Should().Be(Match.BullConfirmed);
    }

    [TestMethod]
    public void Signal_BodyLowBelowAboveOrOnTrend_IsBullBearOrNone()
    {
        // lower wick 3.5 >= 2 x body 1, no upper wick; only the body low varies
        CandleResult below = AfterFlatBars((99.5m, 100.5m, 96m, 100.5m))[10];
        CandleResult above = AfterFlatBars((100.5m, 101.5m, 97m, 101.5m))[10];
        CandleResult onTrend = AfterFlatBars((100m, 101m, 96.5m, 101m))[10];

        // body low 99.5 < trend 100, though it closes above the trend
        below.Match.Should().Be(Match.BullSignal);
        below.Price.Should().Be(100.5m);

        // body low 100.5 > trend 100, though its low is below the trend
        above.Match.Should().Be(Match.BearSignal);
        above.Price.Should().Be(101.5m);

        onTrend.Match.Should().Be(Match.None);
        onTrend.Price.Should().BeNull();
    }

    [TestMethod]
    public void Signal_BodyLowOnTrendOfFlatCloses_ReturnsNone()
    {
        // the average of ten closes is 100.10000000000001 as a double for both prices;
        // the second is what (decimal)100.1 gives on .NET 11
        foreach (decimal price in (decimal[])[100.1m, 100.09999999999999431565811392m])
        {
            List<Bar> bars = [];

            for (int i = 0; i < 10; i++)
            {
                bars.Add(new Bar(EvalDate.AddDays(i), price, price, price, price, 0m));
            }

            bars.Add(new Bar(EvalDate.AddDays(10), price, price, 99m, price, 0m));

            bars.ToHammer()[10].Match.Should().Be(Match.None);
        }
    }

    [TestMethod]
    public void Trend_AfterSeed_IsEmaOfTheClose()
    {
        // 2 trend periods over closes 100, 100, 106: seed 100, then 100 + 2/3 x (106 - 100) = 104
        AfterCloses(103m, 104m, 98m, 104m).Match.Should().Be(Match.BullSignal);    // body low 103
        AfterCloses(105m, 106m, 100m, 106m).Match.Should().Be(Match.BearSignal);  // body low 105

        static CandleResult AfterCloses(decimal open, decimal high, decimal low, decimal close)
        {
            List<Bar> bars = [
                new Bar(EvalDate, 100m, 100m, 100m, 100m, 0m),
                new Bar(EvalDate.AddDays(1), 100m, 100m, 100m, 100m, 0m),
                new Bar(EvalDate.AddDays(2), 106m, 106m, 106m, 106m, 0m),
                new Bar(EvalDate.AddDays(3), open, high, low, close, 0m)];

            return bars.ToHammer(trendPeriods: 2)[3];
        }
    }

    [TestMethod]
    public void Confirmation_NextCloseBeyondSignalClose_IsConfirmed()
    {
        IReadOnlyList<CandleResult> sut = AfterFlatBars(
            (97m, 98m, 88m, 98m),           // body low 97 < trend 100
            (98m, 99m, 90m, 99m),           // closes above 98, and has the shape
            (99m, 100m, 99m, 100m),         // closes above 99, after a confirmation
            (103m, 104m, 94m, 104m),        // body low 103 > trend 99.6
            (104m, 104m, 103m, 103m),       // closes below 104
            (97m, 98m, 88m, 98m),           // body low 97 < trend 100.9
            (97.5m, 98m, 97.5m, 98m),       // closes on 98, not above it
            (103m, 104m, 94m, 104m),        // body low 103 > trend 99.9
            (104.5m, 104.5m, 104m, 104m));  // closes on 104, not below it

        sut[10].Match.Should().Be(Match.BullSignal);
        sut[10].Price.Should().Be(98m);

        sut[11].Match.Should().Be(Match.BullConfirmed);
        sut[11].Price.Should().Be(99m);

        sut[12].Match.Should().Be(Match.None);
        sut[12].Price.Should().BeNull();

        sut[13].Match.Should().Be(Match.BearSignal);
        sut[13].Price.Should().Be(104m);

        sut[14].Match.Should().Be(Match.BearConfirmed);
        sut[14].Price.Should().Be(103m);

        sut[15].Match.Should().Be(Match.BullSignal);
        sut[16].Match.Should().Be(Match.None);

        sut[17].Match.Should().Be(Match.BearSignal);
        sut[18].Match.Should().Be(Match.None);
    }

    [TestMethod]
    public void ShapeLimits_BarOnEachLimit_MatchesAndJustOutsideDoesNot()
    {
        // lower wick 0.3 is 3 x body 0.1
        AfterFlatBars(3, 10, (99.3m, 99.4m, 99m, 99.4m))[10]
            .Match.Should().Be(Match.BullSignal);

        // lower wick 0.29
        AfterFlatBars(3, 10, (99.3m, 99.4m, 99.01m, 99.4m))[10]
            .Match.Should().Be(Match.None);

        // upper wick 0.14 is 10% of size 1.4
        AfterFlatBars(2, 10, (99.5m, 100m, 98.6m, 99.86m))[10]
            .Match.Should().Be(Match.BullSignal);

        // upper wick 0.15
        AfterFlatBars(2, 10, (99.5m, 100m, 98.6m, 99.85m))[10]
            .Match.Should().Be(Match.None);
    }

    [TestMethod]
    public void ShapeLimits_LimitWithoutExactDouble_MatchesOnLimit()
    {
        // lower wick 0.21 is 2.1 x body 0.1
        AfterFlatBars(2.1, 10, (99.3m, 99.4m, 99.09m, 99.4m))[10]
            .Match.Should().Be(Match.BullSignal);

        // upper wick 0.033 is 3.3% of size 1
        AfterFlatBars(2, 3.3, (99.8m, 100m, 99m, 99.967m))[10]
            .Match.Should().Be(Match.BullSignal);
    }

    [TestMethod]
    public void OpenEqualsClose_WithLongLowerWick_Matches()
    {
        CandleResult r = AfterFlatBars((98m, 98m, 95m, 98m))[10];

        r.Match.Should().Be(Match.BullSignal);
        r.Price.Should().Be(98m);
    }

    [TestMethod]
    public void HighEqualsLow_BelowTrend_ReturnsNone()
    {
        CandleResult r = AfterFlatBars((99m, 99m, 99m, 99m))[10];

        r.Match.Should().Be(Match.None);
        r.Price.Should().BeNull();
    }

    [TestMethod]
    public void Warmup_BeforeTrendHasValue_ReturnsNone()
    {
        // the third bar is the first with a trend, the average close 98
        Bar hammer = new(EvalDate, 97m, 98m, 88m, 98m, 0m);

        List<Bar> bars = [
            hammer,
            hammer with { Timestamp = EvalDate.AddDays(1) },
            hammer with { Timestamp = EvalDate.AddDays(2) }];

        IReadOnlyList<CandleResult> sut = bars.ToHammer(trendPeriods: 2);

        sut[0].Match.Should().Be(Match.None);
        sut[1].Match.Should().Be(Match.None);
        sut[2].Match.Should().Be(Match.BullSignal);
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<CandleResult> r = BadBars
            .ToHammer();

        r.Should().HaveCount(502);
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<CandleResult> r0 = Nobars
            .ToHammer();

        r0.Should().BeEmpty();

        IReadOnlyList<CandleResult> r1 = Onebar
            .ToHammer();

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Exceptions_InvalidParameters_ThrowsArgumentOutOfRangeException()
    {
        // bad minimum wick ratio values
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToHammer(minWickRatio: 1.99))
            .ParamName.Should().Be("minWickRatio");

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToHammer(minWickRatio: 5.01));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToHammer(minWickRatio: double.NaN));

        // bad maximum opposite wick percent values
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToHammer(maxOppositeWickPercent: -0.01))
            .ParamName.Should().Be("maxOppositeWickPercent");

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToHammer(maxOppositeWickPercent: 20.01));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToHammer(maxOppositeWickPercent: double.NaN));

        // bad trend periods
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToHammer(trendPeriods: 1))
            .ParamName.Should().Be("trendPeriods");
    }

    private static IReadOnlyList<CandleResult> AfterFlatBars(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] candles)
        => AfterFlatBars(2, 10, candles);

    // ten flat bars at 100 put the trend at exactly 100 for the first candle
    private static IReadOnlyList<CandleResult> AfterFlatBars(
        double minWickRatio,
        double maxOppositeWickPercent,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] candles)
    {
        List<Bar> bars = [];

        for (int i = 0; i < 10; i++)
        {
            bars.Add(new Bar(EvalDate.AddDays(i), 100m, 100m, 100m, 100m, 0m));
        }

        foreach ((decimal open, decimal high, decimal low, decimal close) in candles)
        {
            bars.Add(new Bar(EvalDate.AddDays(bars.Count), open, high, low, close, 0m));
        }

        return bars.ToHammer(minWickRatio, maxOppositeWickPercent);
    }
}
