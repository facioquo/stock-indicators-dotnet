namespace StaticSeries;

[TestClass]
public class InvertedHammerSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<CandleResult> sut = Bars
            .ToInvertedHammer();

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Match == Match.BullSignal).Should().HaveCount(3);
        sut.Where(static x => x.Match == Match.BullConfirmed).Should().HaveCount(1);
        sut.Where(static x => x.Match == Match.BearSignal).Should().HaveCount(6);
        sut.Where(static x => x.Match == Match.BearConfirmed).Should().HaveCount(3);

        // sample values
        CandleResult r60 = sut[60];
        r60.Price.Should().BeNull();
        ((int)r60.Match).Should().Be(0);

        CandleResult r61 = sut[61];
        r61.Price.Should().Be(223.69m);
        r61.Match.Should().Be(Match.BearSignal);

        CandleResult r62 = sut[62];
        r62.Price.Should().Be(223.30m);
        r62.Match.Should().Be(Match.BearConfirmed);

        CandleResult r276 = sut[276];
        r276.Price.Should().Be(257.80m);
        r276.Match.Should().Be(Match.BullSignal);

        CandleResult r277 = sut[277];
        r277.Price.Should().BeNull();
        r277.Match.Should().Be(Match.None);

        CandleResult r477 = sut[477];
        r477.Price.Should().Be(256.86m);
        r477.Match.Should().Be(Match.BullSignal);

        CandleResult r478 = sut[478];
        r478.Price.Should().Be(261.00m);
        r478.Match.Should().Be(Match.BullConfirmed);

        CandleResult r479 = sut[479];
        r479.Price.Should().BeNull();
        r479.Match.Should().Be(Match.None);
    }

    [TestMethod]
    public void Signal_BodyLowBelowAboveOrOnTrend_IsBullBearOrNone()
    {
        // upper wick 3.5 >= 2 x body 1, no lower wick; only the body low varies
        CandleResult below = AfterFlatBars((99.5m, 104m, 99.5m, 100.5m))[10];
        CandleResult above = AfterFlatBars((100.5m, 105m, 100.5m, 101.5m))[10];
        CandleResult onTrend = AfterFlatBars((100m, 104.5m, 100m, 101m))[10];

        // body low 99.5 < trend 100, though it closes above the trend
        below.Match.Should().Be(Match.BullSignal);
        below.Price.Should().Be(100.5m);

        // body low 100.5 > trend 100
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

            bars.Add(new Bar(EvalDate.AddDays(10), price, 101m, price, price, 0m));

            bars.ToInvertedHammer()[10].Match.Should().Be(Match.None);
        }
    }

    [TestMethod]
    public void Trend_AfterSeed_IsEmaOfTheClose()
    {
        // 2 trend periods over closes 100, 100, 106: seed 100, then 100 + 2/3 x (106 - 100) = 104
        AfterCloses(103m, 109m, 103m, 104m).Match.Should().Be(Match.BullSignal);    // body low 103
        AfterCloses(105m, 111m, 105m, 106m).Match.Should().Be(Match.BearSignal);  // body low 105

        static CandleResult AfterCloses(decimal open, decimal high, decimal low, decimal close)
        {
            List<Bar> bars = [
                new Bar(EvalDate, 100m, 100m, 100m, 100m, 0m),
                new Bar(EvalDate.AddDays(1), 100m, 100m, 100m, 100m, 0m),
                new Bar(EvalDate.AddDays(2), 106m, 106m, 106m, 106m, 0m),
                new Bar(EvalDate.AddDays(3), open, high, low, close, 0m)];

            return bars.ToInvertedHammer(trendPeriods: 2)[3];
        }
    }

    [TestMethod]
    public void Confirmation_NextCloseBeyondSignalClose_IsConfirmed()
    {
        IReadOnlyList<CandleResult> sut = AfterFlatBars(
            (97m, 107m, 97m, 98m),          // body low 97 < trend 100
            (98m, 108m, 98m, 99m),          // closes above 98, and has the shape
            (99m, 100m, 99m, 100m),         // closes above 99, after a confirmation
            (103m, 113m, 103m, 104m),       // body low 103 > trend 99.6
            (104m, 104m, 103m, 103m),       // closes below 104
            (97m, 107m, 97m, 98m),          // body low 97 < trend 100.9
            (97.5m, 98m, 97.5m, 98m),       // closes on 98, not above it
            (103m, 113m, 103m, 104m),       // body low 103 > trend 99.9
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
        // upper wick 0.3 is 3 x body 0.1
        AfterFlatBars(3, 10, (99m, 99.4m, 99m, 99.1m))[10]
            .Match.Should().Be(Match.BullSignal);

        // upper wick 0.29
        AfterFlatBars(3, 10, (99m, 99.39m, 99m, 99.1m))[10]
            .Match.Should().Be(Match.None);

        // lower wick 0.14 is 10% of size 1.4
        AfterFlatBars(2, 10, (98.74m, 100m, 98.6m, 99.1m))[10]
            .Match.Should().Be(Match.BullSignal);

        // lower wick 0.15
        AfterFlatBars(2, 10, (98.75m, 100m, 98.6m, 99.1m))[10]
            .Match.Should().Be(Match.None);
    }

    [TestMethod]
    public void ShapeLimits_LimitWithoutExactDouble_MatchesOnLimit()
    {
        // upper wick 0.21 is 2.1 x body 0.1
        AfterFlatBars(2.1, 10, (99m, 99.31m, 99m, 99.1m))[10]
            .Match.Should().Be(Match.BullSignal);

        // lower wick 0.033 is 3.3% of size 1
        AfterFlatBars(2, 3.3, (99.033m, 100m, 99m, 99.2m))[10]
            .Match.Should().Be(Match.BullSignal);
    }

    [TestMethod]
    public void OpenEqualsClose_WithLongUpperWick_Matches()
    {
        CandleResult r = AfterFlatBars((98m, 101m, 98m, 98m))[10];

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
        Bar invertedHammer = new(EvalDate, 97m, 107m, 97m, 98m, 0m);

        List<Bar> bars = [
            invertedHammer,
            invertedHammer with { Timestamp = EvalDate.AddDays(1) },
            invertedHammer with { Timestamp = EvalDate.AddDays(2) }];

        IReadOnlyList<CandleResult> sut = bars.ToInvertedHammer(trendPeriods: 2);

        sut[0].Match.Should().Be(Match.None);
        sut[1].Match.Should().Be(Match.None);
        sut[2].Match.Should().Be(Match.BullSignal);
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<CandleResult> r = BadBars
            .ToInvertedHammer();

        r.Should().HaveCount(502);
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<CandleResult> r0 = Nobars
            .ToInvertedHammer();

        r0.Should().BeEmpty();

        IReadOnlyList<CandleResult> r1 = Onebar
            .ToInvertedHammer();

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Exceptions_InvalidParameters_ThrowsArgumentOutOfRangeException()
    {
        // bad minimum wick ratio values
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToInvertedHammer(minWickRatio: 1.99))
            .ParamName.Should().Be("minWickRatio");

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToInvertedHammer(minWickRatio: 5.01));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToInvertedHammer(minWickRatio: double.NaN));

        // bad maximum opposite wick percent values
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToInvertedHammer(maxOppositeWickPercent: -0.01))
            .ParamName.Should().Be("maxOppositeWickPercent");

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToInvertedHammer(maxOppositeWickPercent: 20.01));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToInvertedHammer(maxOppositeWickPercent: double.NaN));

        // bad trend periods
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToInvertedHammer(trendPeriods: 1))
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

        return bars.ToInvertedHammer(minWickRatio, maxOppositeWickPercent);
    }
}
