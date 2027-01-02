namespace StaticSeries;

[TestClass]
public class BetaSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public void All_WithAllBetaType_ReturnsExpectedResult()
    {
        IReadOnlyList<BetaResult> sut = OtherBars
            .ToBeta(Bars, 20, BetaType.All);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Beta != null).Should().HaveCount(482);
        sut.Where(static x => x.BetaUp != null).Should().HaveCount(482);
        sut.Where(static x => x.BetaDown != null).Should().HaveCount(482);

        // sample values
        BetaResult r19 = sut[19];
        r19.Beta.Should().BeNull();
        r19.BetaUp.Should().BeNull();
        r19.BetaDown.Should().BeNull();
        r19.Ratio.Should().BeNull();
        r19.Convexity.Should().BeNull();

        BetaResult r20 = sut[20];
        r20.Beta.Should().BeApproximately(1.5139, Money4);
        r20.BetaUp.Should().BeApproximately(1.8007, Money4);
        r20.BetaDown.Should().BeApproximately(0.3292, Money4);
        r20.Ratio.Should().BeApproximately(5.4693, Money4);
        r20.Convexity.Should().BeApproximately(2.1652, Money4);
        r20.ReturnsEval.Should().BeApproximately(-0.010678, Money6);
        r20.ReturnsMrkt.Should().BeApproximately(0.000419, Money6);

        BetaResult r249 = sut[249];
        r249.Beta.Should().BeApproximately(1.9200, Money4);
        r249.BetaUp.Should().BeApproximately(-1.2289, Money4);
        r249.BetaDown.Should().BeApproximately(-0.3956, Money4);
        r249.Ratio.Should().BeApproximately(3.1066, Money4);
        r249.Convexity.Should().BeApproximately(0.6944, Money4);

        BetaResult r501 = sut[501];
        r501.Beta.Should().BeApproximately(1.5123, Money4);
        r501.BetaUp.Should().BeApproximately(2.0721, Money4);
        r501.BetaDown.Should().BeApproximately(1.5908, Money4);
        r501.Ratio.Should().BeApproximately(1.3026, Money4);
        r501.Convexity.Should().BeApproximately(0.2316, Money4);
    }

    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<BetaResult> sut = OtherBars
            .ToBeta(Bars, 20);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Beta != null).Should().HaveCount(482);

        // sample value
        BetaResult r = sut[501];
        r.Beta.Should().BeApproximately(1.5123, Money4);
    }

    [TestMethod]
    public void Up_WithUpBetaType_ReturnsExpectedResult()
    {
        IReadOnlyList<BetaResult> sut = OtherBars
            .ToBeta(Bars, 20, BetaType.Up);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.BetaUp != null).Should().HaveCount(482);

        // sample value
        BetaResult r = sut[501];
        r.BetaUp.Should().BeApproximately(2.0721, Money4);
    }

    [TestMethod]
    public void Down_WithDownBetaType_ReturnsExpectedResult()
    {
        IReadOnlyList<BetaResult> sut = OtherBars
            .ToBeta(Bars, 20, BetaType.Down);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.BetaDown != null).Should().HaveCount(482);

        // sample value
        BetaResult r = sut[501];
        r.BetaDown.Should().BeApproximately(1.5908, Money4);
    }

    [TestMethod]
    public void NearlyConstantReturns_AtTwiceTheMarket_ReturnsTwo()
    {
        DateTime start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        List<TimeValue> market = [new(start, 100)];
        List<TimeValue> eval = [new(start, 100)];

        for (int i = 1; i <= 20; i++)
        {
            double rate = i % 3 == 0 ? 0.010000001 : 0.01;
            DateTime timestamp = start.AddDays(i);

            market.Add(new(timestamp, market[^1].Value * (1 + rate)));
            eval.Add(new(timestamp, eval[^1].Value * (1 + (2 * rate))));
        }

        eval.ToBeta(market, 20)[^1].Beta.Should().BeApproximately(2, 1e-5);
    }

    [TestMethod]
    public void Returns_WithSmallMoveAtHighPrice_AreExact()
    {
        DateTime start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        List<TimeValue> prices = [new(start, 100_000), new(start.AddDays(1), 100_000.015625)];

        prices.ToBeta(prices, 1)[1].ReturnsEval.Should().Be(0.015625 / 100_000);
    }

    [TestMethod]
    public void UseReusable_ClosePrice_ReturnsExpectedResult()
    {
        IReadOnlyList<BetaResult> sut = OtherBars
            .Use(CandlePart.Close)
            .ToBeta(Bars.Use(CandlePart.Close), 20);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Beta != null).Should().HaveCount(482);
    }

    [TestMethod]
    public void ChainFromResults_ToSma_ReturnsExpectedResult()
    {
        IReadOnlyList<SmaResult> sut = OtherBars
            .ToBeta(Bars, 20)
            .ToSma(10);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Sma != null).Should().HaveCount(473);
    }

    [TestMethod]
    public void Chainee_FromSma_ReturnsExpectedResult()
    {
        IReadOnlyList<BetaResult> sut = Bars
            .ToSma(2)
            .ToBeta(OtherBars.ToSma(2), 20);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Beta != null).Should().HaveCount(481);
        sut.Where(static x => x.Beta is double.NaN).Should().BeEmpty();
        sut.Where(static x => x.ReturnsEval is double.NaN || x.ReturnsMrkt is double.NaN).Should().BeEmpty();
        sut[1].ReturnsEval.Should().BeNull();
    }

    [TestMethod]
    public void IncalculableReturn_InWindow_GivesNullBeta()
    {
        List<Bar> evalBars = [.. OtherBars];
        evalBars[200] = evalBars[200] with { Close = 0 };

        IReadOnlyList<BetaResult> sut = evalBars.ToBeta(Bars, 20);

        // nothing before the first period to return from
        sut[0].ReturnsEval.Should().BeNull();
        sut[0].ReturnsMrkt.Should().BeNull();

        sut[200].ReturnsEval.Should().Be(-1);
        sut[200].Beta.Should().NotBeNull();

        sut[201].ReturnsEval.Should().BeNull();
        sut.Skip(201).Take(20).Should().OnlyContain(static x => x.Beta == null);

        // recovers once the window has passed it
        sut[221].Should().BeEquivalentTo(OtherBars.ToBeta(Bars, 20)[221]);
    }

    [TestMethod]
    public void IncalculableReturn_InWindow_GivesNullForItsMarketDirection()
    {
        List<Bar> evalBars = [.. OtherBars];
        evalBars[200] = evalBars[200] with { Close = 0 };

        IReadOnlyList<BetaResult> sut = evalBars.ToBeta(Bars, 20, BetaType.All);
        IReadOnlyList<BetaResult> clean = OtherBars.ToBeta(Bars, 20, BetaType.All);

        // the market rose in the period without an evaluated return
        sut[201].ReturnsMrkt.Should().BePositive();
        sut.Skip(201).Take(20).Should().OnlyContain(static x => x.BetaUp == null
            && x.BetaDown != null && x.Ratio == null && x.Convexity == null);

        // recovers once the window has passed it
        sut.Skip(221).Should().BeEquivalentTo(clean.Skip(221));
    }

    [TestMethod]
    public void IncalculableMarketReturn_InWindow_IsLeftOutOfUpAndDown()
    {
        List<Bar> mrktBars = [.. Bars];
        mrktBars[200] = mrktBars[200] with { Close = 0 };

        IReadOnlyList<BetaResult> sut = OtherBars.ToBeta(mrktBars, 20, BetaType.All);

        sut[201].ReturnsMrkt.Should().BeNull();
        sut.Skip(201).Take(20).Should().OnlyContain(static x => x.Beta == null
            && x.BetaUp != null && x.BetaDown != null && x.Ratio != null && x.Convexity != null);
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<BetaResult> r1 = BadBars
            .ToBeta(BadBars, 15);

        r1.Should().HaveCount(502);
        r1.Where(static x => x.Beta is double.NaN).Should().BeEmpty();

        IReadOnlyList<BetaResult> r2 = BadBars
            .ToBeta(BadBars, 15, BetaType.Up);

        r2.Should().HaveCount(502);
        r2.Where(static x => x.BetaUp is double.NaN).Should().BeEmpty();

        IReadOnlyList<BetaResult> r3 = BadBars
            .ToBeta(BadBars, 15, BetaType.Down);

        r3.Should().HaveCount(502);
        r3.Where(static x => x.BetaDown is double.NaN).Should().BeEmpty();
    }

    [TestMethod]
    public void BigBarValues_DoesNotFail()
    {
        IReadOnlyList<BetaResult> r = BigBars
            .ToBeta(BigBars, 150, BetaType.All);

        r.Should().HaveCount(1246);
    }

    [TestMethod]
    public void BetaMsft_AgainstSpx_MatchesPublishedValue()
    {
        // should produce 0.91 for 5-yr monthly values
        // multiple reputable sites show this number
        /*
          https://finance.yahoo.com/bar/MSFT
          https://www.zacks.com/stock/chart/MSFT/fundamental/beta
          https://www.nasdaq.com/market-activity/stocks/msft
        */

        IReadOnlyList<Bar> evalBars = Data.GetMsft();
        IReadOnlyList<Bar> mktBars = Data.GetSpx();

        IReadOnlyList<BetaResult> sut = evalBars
            .Aggregate(BarInterval.Month)
            .ToBeta(mktBars.Aggregate(BarInterval.Month), 60);

        sut[385].Beta.Should().BeApproximately(0.91, 0.005);
    }

    [TestMethod]
    public void Removed_WithWarmupPeriods_TruncatesResults()
    {
        IReadOnlyList<BetaResult> sut = OtherBars
            .ToBeta(Bars, 20)
            .RemoveWarmupPeriods();

        // assertions
        sut.Should().HaveCount(502 - 20);

        BetaResult last = sut[^1];
        last.Beta.Should().BeApproximately(1.5123, Money4);
    }

    [TestMethod]
    public void SameSame_AgainstSelf_ReturnsBetaOne()
    {
        // Beta should be 1 if evaluating against self
        IReadOnlyList<BetaResult> sut = Bars
            .ToBeta(Bars, 20);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Beta != null).Should().HaveCount(482);

        // sample value
        BetaResult r = sut[501];
        r.Beta.Should().BeApproximately(1, Money4);
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<BetaResult> r0 = Nobars
            .ToBeta(Nobars, 5);

        r0.Should().BeEmpty();

        IReadOnlyList<BetaResult> r1 = Onebar
            .ToBeta(Onebar, 5);

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void NoMatch_MismatchedTimestamps_ThrowsInvalidBarsException()
    {
        IReadOnlyList<Bar> barA =
        [
            new(DateTime.Parse("1/1/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/2/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/3/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/4/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/5/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/6/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/7/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/8/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/9/2020", invariantCulture), 0, 0, 0, 1234, 0)
        ];

        IReadOnlyList<Bar> barB =
        [
            new(DateTime.Parse("1/1/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/2/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/3/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("2/4/2020", invariantCulture), 0, 0, 0, 1234, 0), // abberrant
            new(DateTime.Parse("1/5/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/6/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/7/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/8/2020", invariantCulture), 0, 0, 0, 1234, 0),
            new(DateTime.Parse("1/9/2020", invariantCulture), 0, 0, 0, 1234, 0)
        ];

        Assert.ThrowsExactly<InvalidBarsException>(
            () => barA.ToBeta(barB, 3));
    }

    [TestMethod]
    public void Exceptions_InvalidParameters_ThrowsExpectedException()
    {
        // bad lookback period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => Bars.ToBeta(OtherBars, 0));

        // bad evaluation bars
        IReadOnlyList<Bar> eval = Data.GetCompare(300).ToList();

        Assert.ThrowsExactly<InvalidBarsException>(
            () => Bars.ToBeta(eval, 30));
    }
}
