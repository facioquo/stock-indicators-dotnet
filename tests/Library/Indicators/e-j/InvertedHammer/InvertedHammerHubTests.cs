namespace StreamHubs;

[TestClass]
public class InvertedHammerHubTests : StreamHubTestBase, ITestBarObserver
{
    [TestMethod]
    public void BarObserver_WithWarmupLateArrivalAndRemoval_MatchesSeriesExactly()
    {
        // setup bar provider
        BarHub barHub = new();

        // prefill bars to provider
        for (int i = 0; i < 20; i++)
        {
            barHub.Add(Bars[i]);
        }

        // initialize observer
        InvertedHammerHub invertedHammerHub = barHub
            .ToInvertedHammerHub(2, 10, 10);

        // fetch initial results (early)
        IReadOnlyList<CandleResult> actuals
            = invertedHammerHub.Results;

        // emulate adding bars to provider
        for (int i = 20; i < barsCount; i++)
        {
            // skip one (add later)
            if (i == 80)
            {
                continue;
            }

            Bar q = Bars[i];
            barHub.Add(q);

            // resend duplicate bars
            if (i is > 100 and < 105)
            {
                barHub.Add(q);
            }
        }

        // late arrival
        barHub.Add(Bars[80]);

        // delete
        barHub.RemoveAt(removeAtIndex);

        // time-series, for comparison
        IReadOnlyList<CandleResult> expected = RevisedBars.ToInvertedHammer(2, 10, 10);

        // assert, should equal series
        actuals.Should().HaveCount(barsCount - 1);
        actuals.IsExactly(expected);

        invertedHammerHub.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void LateArrival_JustBeforeSignal_ChangesSignal()
    {
        // 2 trend periods: 100 after two bars, 80 after the third, 60 with the late bar
        List<Bar> bars = [
            new Bar(EvalDate, 100m, 100m, 100m, 100m, 0m),
            new Bar(EvalDate.AddDays(1), 100m, 100m, 100m, 100m, 0m),
            new Bar(EvalDate.AddDays(2), 70m, 70m, 70m, 70m, 0m),
            new Bar(EvalDate.AddDays(3), 50m, 50m, 50m, 50m, 0m),
            new Bar(EvalDate.AddDays(4), 63m, 68m, 63m, 64m, 0m)];

        BarHub barHub = new();
        InvertedHammerHub observer = barHub.ToInvertedHammerHub(2, 10, 2);

        foreach (Bar bar in bars.Where(static (_, i) => i != 3))
        {
            barHub.Add(bar);
        }

        // body low 63 < trend 80
        observer.Results[3].Match.Should().Be(Match.BullSignal);

        // late arrival
        barHub.Add(bars[3]);

        // body low 63 > trend 60
        observer.Results[4].Match.Should().Be(Match.BearSignal);
        observer.Results.IsExactly(bars.ToInvertedHammer(2, 10, 2));

        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void FormingBarUpdate_AfterLowerClose_KeepsPriorTrend()
    {
        // the trend is 100 after ten flat bars
        List<Bar> bars = [];

        for (int i = 0; i < 10; i++)
        {
            bars.Add(new Bar(EvalDate.AddDays(i), 100m, 100m, 100m, 100m, 0m));
        }

        BarHub barHub = new();
        InvertedHammerHub observer = barHub.ToInvertedHammerHub(2, 10, 10);
        barHub.Add(bars);

        // the forming bar would take the trend down to 92.7
        barHub.Add(new Bar(EvalDate.AddDays(10), 100m, 100m, 60m, 60m, 0m));

        bars.Add(new Bar(EvalDate.AddDays(10), 97m, 107m, 97m, 98m, 0m));
        barHub.Add(bars[10]);

        // body low 97 < trend 100
        observer.Results[10].Match.Should().Be(Match.BullSignal);
        observer.Results.IsExactly(bars.ToInvertedHammer(2, 10, 10));

        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void Correction_OfBarThatSeedsTrend_ChangesSignal()
    {
        // 4 trend periods: 100 after four bars, 80 with the revised bar
        List<Bar> bars = [
            new Bar(EvalDate, 100m, 100m, 100m, 100m, 0m),
            new Bar(EvalDate.AddDays(1), 100m, 100m, 100m, 100m, 0m),
            new Bar(EvalDate.AddDays(2), 100m, 100m, 100m, 100m, 0m),
            new Bar(EvalDate.AddDays(3), 100m, 100m, 100m, 100m, 0m),
            new Bar(EvalDate.AddDays(4), 90m, 101m, 90m, 91m, 0m)];

        BarHub barHub = new();
        InvertedHammerHub observer = barHub.ToInvertedHammerHub(2, 10, 4);
        barHub.Add(bars);

        // body low 90 < trend 100
        observer.Results[4].Match.Should().Be(Match.BullSignal);

        bars[1] = new Bar(EvalDate.AddDays(1), 20m, 20m, 20m, 20m, 0m);
        barHub.Add(bars[1]);

        // body low 90 > trend 80
        observer.Results[4].Match.Should().Be(Match.BearSignal);
        observer.Results.IsExactly(bars.ToInvertedHammer(2, 10, 4));

        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void RemoveAllBars_ThenShapeBarFirst_ReturnsNone()
    {
        // body low 97 < trend 100 after ten flat bars
        Bar invertedHammer = new(EvalDate.AddDays(10), 97m, 107m, 97m, 98m, 0m);

        BarHub barHub = new();
        InvertedHammerHub observer = barHub.ToInvertedHammerHub(2, 10, 10);

        for (int i = 0; i < 10; i++)
        {
            barHub.Add(new Bar(EvalDate.AddDays(i), 100m, 100m, 100m, 100m, 0m));
        }

        barHub.Add(invertedHammer);
        observer.Results[10].Match.Should().Be(Match.BullSignal);

        barHub.RemoveRange(0, notify: true);
        barHub.Add(invertedHammer);

        // the first bar has no trend
        observer.Results.Should().ContainSingle();
        observer.Results[0].Match.Should().Be(Match.None);

        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void WithCachePruning_MatchesSeriesExactly()
    {
        const int maxCacheSize = 50;
        const int totalBars = 100;

        IReadOnlyList<Bar> bars = Bars.Take(totalBars).ToList();
        IReadOnlyList<CandleResult> expected = bars
            .ToInvertedHammer(2, 10, 10)
            .TakeLast(maxCacheSize)
            .ToList();

        // Setup with cache limit
        BarHub barHub = new(maxCacheSize);
        InvertedHammerHub observer = barHub.ToInvertedHammerHub(2, 10, 10);

        // Stream more bars than cache can hold
        barHub.Add(bars);

        // Verify cache was pruned
        barHub.Bars.Should().HaveCount(maxCacheSize);
        observer.Results.Should().HaveCount(maxCacheSize);

        // Streaming results should match last N from full series (original series with front chopped off)
        // NOT recomputation on just the cached bars (which would have different warmup)
        observer.Results.IsExactly(expected);

        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void WithCachePruning_HeadCorrection_KeepsConfirmationOfPrunedSignal()
    {
        const int maxCacheSize = 12;

        // ten flat bars put the trend at 100, a signal below it, the bar that confirms it, then flat bars
        List<Bar> bars = [];

        for (int i = 0; i < 23; i++)
        {
            bars.Add(new Bar(EvalDate.AddDays(i), 100m, 100m, 100m, 100m, 0m));
        }

        bars[10] = new Bar(EvalDate.AddDays(10), 97m, 107m, 97m, 98m, 0m);
        bars[11] = new Bar(EvalDate.AddDays(11), 98m, 99m, 98m, 99m, 0m);

        BarHub barHub = new(maxCacheSize);
        InvertedHammerHub observer = barHub.ToInvertedHammerHub(2, 10, 10);
        barHub.Add(bars);

        // the signal is pruned and its confirmation is the oldest bar kept
        barHub.Bars[0].Timestamp.Should().Be(bars[11].Timestamp);
        observer.Results[0].Match.Should().Be(Match.BullConfirmed);

        // revise the oldest bar, keeping its close
        bars[11] = bars[11] with { High = 99.5m };
        barHub.Add(bars[11]);

        observer.Results[0].Match.Should().Be(Match.BullConfirmed);
        observer.Results.IsExactly(bars.ToInvertedHammer(2, 10, 10).TakeLast(maxCacheSize).ToList());

        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void CacheBelowWarmup_ThrowsArgumentOutOfRangeException()
    {
        // the first bar with a trend follows the 10 bars that seed it
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => new BarHub(10).ToInvertedHammerHub(2, 10, 10));

        BarHub barHub = new(11);
        _ = barHub.ToInvertedHammerHub(2, 10, 10);

        barHub.MinCacheSize.Should().Be(11);
    }

    [TestMethod]
    public override void ToStringOverride_ReturnsExpectedName()
    {
        InvertedHammerHub hub = new(new BarHub(), 2.25, 10.75, 10);
        hub.ToString().Should().Be("INVERTED-HAMMER(2.25,10.75,10)");
        hub.Name.Should().Be(new InvertedHammerList(2.25, 10.75, 10).Name);
    }
}
