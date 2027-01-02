namespace StreamHubs;

[TestClass]
public class RsiHubTests : StreamHubTestBase, ITestChainObserver, ITestChainProvider
{
    private const int lookbackPeriods = 5;

    [TestMethod]
    public void NoPriceChange_WithPruningRollbackAndRestore_MatchesSeriesExactly()
    {
        // pruning, the late bar, the removal, and the snapshot all fall where the price holds
        IReadOnlyList<Bar> bars = StaticSeries.RsiSeriesTests.ThenFlat(220);
        BarHub barHub = new(60);
        Action<IEnumerable<Bar>> assertHubs = Subscribe(barHub);

        barHub.Add(bars.Take(180).Where(static (_, i) => i != 130));
        barHub.Add(bars[130]);
        assertHubs(bars.Take(180));

        barHub.Remove(bars[135]);
        IReadOnlyList<Bar> expected = [.. bars.Where(static (_, i) => i != 135)];
        assertHubs(expected.Take(179));

        BarHub restored = new(60);
        Action<IEnumerable<Bar>> assertRestored = Subscribe(restored);
#pragma warning disable FQSI0001 // experimental snapshot members, exercised on purpose
        restored.RestoreSnapshot(barHub.CaptureSnapshot());
#pragma warning restore FQSI0001
        restored.Add(bars.Skip(180));
        assertRestored(expected);

        static Action<IEnumerable<Bar>> Subscribe(BarHub source)
        {
            RsiHub rsi = source.ToRsiHub(14);
            StochRsiHub stochRsi = source.ToStochRsiHub(14, 14, 3, 1);
            ConnorsRsiHub connorsRsi = source.ToConnorsRsiHub(3, 2, 20);

            return bars => {
                List<Bar> all = [.. bars];
                rsi.Results.IsExactly(all.ToRsi(14).TakeLast(rsi.Results.Count));
                stochRsi.Results.IsExactly(all.ToStochRsi(14, 14, 3, 1).TakeLast(stochRsi.Results.Count));
                connorsRsi.Results.IsExactly(all.ToConnorsRsi(3, 2, 20).TakeLast(connorsRsi.Results.Count));
            };
        }
    }

    [TestMethod]
    public void SinglePeriod_MatchesSeries() =>
        // one period turns an unchanged close into 0/0 averages, which Series scores 100
        Bars.ToRsiHub(1).Results.IsExactly(Bars.ToRsi(1));

    [TestMethod]
    public void Results_WithAnyInput_AreAlwaysBounded()
    {
        IReadOnlyList<RsiResult> sut = Bars.ToRsiHub(14).Results;
        sut.IsBetween(static x => x.Rsi, 0d, 100d);
    }

    [TestMethod]
    public void Boundary_WithRandomBars_StaysWithinBounds()
    {
        IReadOnlyList<RsiResult> sut = Data
            .GetRandom(2500)
            .ToRsiHub(14)
            .Results;

        sut.IsBetween(static x => x.Rsi, 0d, 100d);
    }

    [TestMethod]
    public void BarObserver_WithWarmupLateArrivalAndRemoval_MatchesSeriesExactly()
    {
        // setup bar provider hub
        BarHub barHub = new();

        // prefill bars at provider
        barHub.Add(Bars.Take(20));

        // initialize observer
        RsiHub observer = barHub.ToRsiHub(lookbackPeriods);

        // fetch initial results (early)
        IReadOnlyList<RsiResult> sut = observer.Results;

        // emulate adding bars to provider hub
        for (int i = 20; i < barsCount; i++)
        {
            // skip one (add later)
            if (i == 80) { continue; }

            Bar q = Bars[i];
            barHub.Add(q);

            // resend duplicate bars
            if (i is > 100 and < 105) { barHub.Add(q); }
        }

        // late arrival, should equal series
        barHub.Add(Bars[80]);

        IReadOnlyList<RsiResult> expectedOriginal = Bars.ToRsi(lookbackPeriods);
        sut.IsExactly(expectedOriginal);

        // delete, should equal series (revised)
        barHub.RemoveAt(removeAtIndex);

        IReadOnlyList<RsiResult> expectedRevised = RevisedBars.ToRsi(lookbackPeriods);
        sut.IsExactly(expectedRevised);
        sut.Should().HaveCount(barsCount - 1);

        // cleanup
        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void WithCachePruning_MatchesSeriesExactly()
    {
        const int maxCacheSize = 50;
        const int totalBars = 100;

        IReadOnlyList<Bar> bars = Bars.Take(totalBars).ToList();
        IReadOnlyList<RsiResult> expected = bars
            .ToRsi(lookbackPeriods)
            .TakeLast(maxCacheSize)
            .ToList();

        // Setup with cache limit
        BarHub barHub = new(maxCacheSize);
        RsiHub observer = barHub.ToRsiHub(lookbackPeriods);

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
    public void ChainObserver_ChainedProvider_MatchesSeriesExactly()
    {
        const int rsiPeriods = 12;
        const int emaPeriods = 14;

        // setup bar provider hub
        BarHub barHub = new();

        // initialize observer
        RsiHub observer = barHub
            .ToEmaHub(emaPeriods)
            .ToRsiHub(rsiPeriods);

        // emulate bar stream
        for (int i = 0; i < barsCount; i++) { barHub.Add(Bars[i]); }

        // final results
        IReadOnlyList<RsiResult> sut = observer.Results;

        // time-series, for comparison
        IReadOnlyList<RsiResult> expected = Bars
            .ToEma(emaPeriods)
            .ToRsi(rsiPeriods);

        // assert, should equal series
        sut.IsExactly(expected);
        sut.Should().HaveCount(barsCount);

        // cleanup
        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public void ChainProvider_MatchesSeriesExactly()
    {
        const int rsiPeriods = 20;
        const int emaPeriods = 12;

        // setup bar provider hub
        BarHub barHub = new();

        // initialize observer
        EmaHub observer = barHub
            .ToRsiHub(rsiPeriods)
            .ToEmaHub(emaPeriods);

        // emulate adding bars to provider hub
        for (int i = 0; i < barsCount; i++)
        {
            // skip one (add later)
            if (i == 80) { continue; }

            Bar q = Bars[i];
            barHub.Add(q);

            // resend duplicate bars
            if (i is > 100 and < 105) { barHub.Add(q); }
        }

        // late arrival
        barHub.Add(Bars[80]);

        // delete
        barHub.RemoveAt(removeAtIndex);

        // final results
        IReadOnlyList<EmaResult> sut = observer.Results;

        // time-series, for comparison (revised)
        IReadOnlyList<EmaResult> expected = RevisedBars
            .ToRsi(rsiPeriods)
            .ToEma(emaPeriods);

        // assert, should equal series
        sut.Should().HaveCount(barsCount - 1);
        sut.IsExactly(expected);

        // cleanup
        observer.Unsubscribe();
        barHub.EndTransmission();
    }

    [TestMethod]
    public override void ToStringOverride_ReturnsExpectedName()
    {
        RsiHub hub = new(new BarHub(), 14);
        hub.ToString().Should().Be("RSI(14)");
    }
}
