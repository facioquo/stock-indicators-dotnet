// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

/// <summary>
/// Every stream hub chained after Renko, whose bricks outlive the bars that made them, can share
/// one timestamp, and can outnumber the bars. Once pruned, each hub holds the newest results of
/// the same chain that never pruned, as bars arrive, after a correction, and after a restore.
/// </summary>
[TestClass]
public class AfterRenko : TestBase
{
    private const int CacheSize = 150;
    private const int Total = 400;
    private const int LaterBars = 5;

    // from more bricks than the cache holds to fewer bricks than pruned bars
    private static readonly decimal[] BrickSizes = [0.5m, 1m, 1.5m, 2.5m];

    public static IEnumerable<object[]> Hubs => PrunedCorrection.Hubs;

    public static IEnumerable<object[]> Chains => [
        ["Renko > Renko", static (IBarProvider<IBar> s) => s.ToRenkoHub(3m).ToEmaHub(5).Results],
        ["Renko > Renko, bricks", static (IBarProvider<IBar> s) => s.ToRenkoHub(0.5m).Results],
        ["BarAggregator, filled", static (IBarProvider<IBar> s) => s.ToBarAggregatorHub(BarInterval.Day, GapFillMode.ForwardFill).ToEmaHub(5).Results],
        ["BarAggregator", static (IBarProvider<IBar> s) => s.ToBarAggregatorHub(BarInterval.Week).ToEmaHub(5).Results],
        ["EMA > EMA", static (IBarProvider<IBar> s) => s.ToEmaHub(5).ToEmaHub(5).Results]];

    [TestMethod]
    public void BrickSizes_CoverSharedTimestampsAndBrickPruning()
    {
        foreach (decimal brickSize in BrickSizes)
        {
            (BarHub _, RenkoHub renko, IReadOnlyList<ISeries> _) = Build(brickSize, static s => s.ToEmaHub(5).Results, null);
            renko.Results.GroupBy(static b => b.Timestamp).Should().Contain(static g => g.Count() > 1);
        }

        BuildBricks(BrickSizes[0]).Should().BeGreaterThan(CacheSize * 2);
        BuildBricks(BrickSizes[^1]).Should().BeLessThan(CacheSize);

        static int BuildBricks(decimal brickSize)
            => Bars.Take(Total).ToList().ToRenko(brickSize).Count;
    }

    [TestMethod]
    [DynamicData(nameof(Hubs))]
    [DynamicData(nameof(Chains))]
    public void Pruned_MatchesUnprunedChain(string name, Func<IBarProvider<IBar>, IReadOnlyList<ISeries>> attach)
    {
        ArgumentNullException.ThrowIfNull(attach);

        foreach (decimal brickSize in BrickSizes)
        {
            (BarHub bars, RenkoHub renko, IReadOnlyList<ISeries> pruned) = Build(brickSize, attach, CacheSize);
            (BarHub allBars, RenkoHub allBricks, IReadOnlyList<ISeries> unpruned) = Build(brickSize, attach, null);

            renko.Results.Should().Equal(allBricks.Results.TakeLast(renko.Results.Count));
            AssertTail(pruned, unpruned, $"{name} after {brickSize} bricks");

            foreach (Bar bar in Bars.Skip(Total).Take(LaterBars))
            {
                bars.Add(bar);
                allBars.Add(bar);
                AssertTail(pruned, unpruned, $"{name} after {brickSize} bricks at {bar.Timestamp:d}");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Hubs))]
    [DynamicData(nameof(Chains))]
    public void PrunedCorrection_MatchesUnprunedChain(string name, Func<IBarProvider<IBar>, IReadOnlyList<ISeries>> attach)
    {
        ArgumentNullException.ThrowIfNull(attach);

        foreach (decimal brickSize in BrickSizes)
        {
            foreach (string position in new[] { "oldest", "middle", "recent" })
            {
                (BarHub bars, RenkoHub renko, IReadOnlyList<ISeries> pruned) = Build(brickSize, attach, CacheSize);
                (BarHub allBars, RenkoHub allBricks, IReadOnlyList<ISeries> unpruned) = Build(brickSize, attach, null);

                // corrections reach back to the oldest bar held that is newer than every pruned brick and result
                DateTime lastPruned = new[] { LastPruned(renko.Results, allBricks.Results), LastPruned(pruned, unpruned) }.Max();
                int first = bars.Results.ToList().FindIndex(b => b.Timestamp > lastPruned);
                Bar target = (Bar)bars.Results[position switch {
                    "oldest" => first,
                    "middle" => (first + bars.Results.Count) / 2,
                    _ => bars.Results.Count - 3
                }];

                // a larger move, so the replay makes more bricks than it replaces
                Bar corrected = target with { High = target.High * 1.02m, Close = target.Close * 1.02m };
                bars.Add(corrected);
                allBars.Add(corrected);
                pruned.Count.Should().BeLessThanOrEqualTo(CacheSize, $"{name} after {brickSize} bricks prunes with the rebuild");
                AssertTail(pruned, unpruned, $"{name} after {brickSize} bricks, corrected at {target.Timestamp:d}");

                bars.Add(Bars.Skip(Total).Take(LaterBars));
                allBars.Add(Bars.Skip(Total).Take(LaterBars));
                AssertTail(pruned, unpruned, $"{name} after {brickSize} bricks, past the correction at {target.Timestamp:d}");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Hubs))]
    [DynamicData(nameof(Chains))]
    public void Restored_MatchesUninterruptedChain(string name, Func<IBarProvider<IBar>, IReadOnlyList<ISeries>> attach)
    {
        foreach (decimal brickSize in BrickSizes)
        {
            SnapshotCoverage.AssertRestore(name, s => attach(s.ToRenkoHub(brickSize)), CacheSize);
            SnapshotCoverage.AssertRestore(name, s => attach(s.ToRenkoHub(brickSize)), null);

            // emptied past every brick, a gap-filling aggregator has no bar to fill from, but its restored copy does
            if (name == "BarAggregator, filled")
            {
                continue;
            }

            SnapshotCoverage.AssertEmptiedRestore(
                name, s => attach(s.ToRenkoHub(brickSize)), static hub => hub.RemoveRange(hub.Cache[0].Timestamp, notify: true));
        }
    }

    [TestMethod]
    public void PrunedThenGivenOlderBars_RemovalsReachChainedHubs()
    {
        IReadOnlyList<Bar> bars = Bars.Take(Total).ToList();
        BarHub barHub = new(CacheSize);
        EmaHub ema = barHub.ToEmaHub(5);
        barHub.Add(bars);
        barHub.RemoveRange(0, notify: true);

        barHub.Add(bars.Take(20));
        barHub.RemoveAt(0);
        ema.Results.Select(static r => r.Timestamp).Should().Equal(barHub.Results.Select(static b => b.Timestamp));

        barHub.RemoveRange(0, notify: true);
        ema.Results.Should().BeEmpty();
    }

    public static IEnumerable<object[]> SeriesChains => [
        ["EMA", static (IBarProvider<IBar> s) => s.ToEmaHub(5).Results, static (IReadOnlyList<RenkoResult> b) => b.ToEma(5)],
        ["Stoch", static (IBarProvider<IBar> s) => s.ToStochHub(14, 3, 3).Results, static (IReadOnlyList<RenkoResult> b) => b.ToStoch(14, 3, 3)],
        ["Ichimoku", static (IBarProvider<IBar> s) => s.ToIchimokuHub(3, 9, 20).Results, static (IReadOnlyList<RenkoResult> b) => b.ToIchimoku(3, 9, 20)],
        ["Correlation", static (IBarProvider<IBar> s) => s.ToCorrelationHub(s.ToEmaHub(5), 20).Results, static (IReadOnlyList<RenkoResult> b) => b.ToCorrelation(b.ToEma(5), 20)]];

    [TestMethod]
    [DynamicData(nameof(SeriesChains))]
    public void Pruned_MatchesSeries(
        string name,
        Func<IBarProvider<IBar>, IReadOnlyList<ISeries>> attach,
        Func<IReadOnlyList<RenkoResult>, IReadOnlyList<ISeries>> toSeries)
    {
        ArgumentNullException.ThrowIfNull(attach);
        ArgumentNullException.ThrowIfNull(toSeries);

        foreach (decimal brickSize in BrickSizes)
        {
            (BarHub _, RenkoHub renko, IReadOnlyList<ISeries> results) = Build(brickSize, attach, CacheSize);

            results.Should().HaveCount(renko.Results.Count);
            AssertTail(results, toSeries(Bars.Take(Total).ToList().ToRenko(brickSize)), $"{name} after {brickSize} bricks");
        }
    }

    [TestMethod]
    [DynamicData(nameof(SeriesChains))]
    public void AttachedToExistingBricks_MatchesSeries(
        string name,
        Func<IBarProvider<IBar>, IReadOnlyList<ISeries>> attach,
        Func<IReadOnlyList<RenkoResult>, IReadOnlyList<ISeries>> toSeries)
    {
        ArgumentNullException.ThrowIfNull(attach);
        ArgumentNullException.ThrowIfNull(toSeries);

        foreach (decimal brickSize in BrickSizes)
        {
            BarHub barHub = new();
            RenkoHub renko = barHub.ToRenkoHub(brickSize);
            barHub.Add(Bars.Take(Total));

            IReadOnlyList<ISeries> results = attach(renko);
            AssertAll($"{name} joining {brickSize} bricks");

            barHub.Add(Bars.Skip(Total).Take(LaterBars));
            AssertAll($"{name} after joining {brickSize} bricks");

            void AssertAll(string because)
            {
                results.Should().HaveCount(renko.Results.Count, because);
                AssertTail(results, toSeries(barHub.Results.ToRenko(brickSize)), because);
            }
        }
    }

    [TestMethod]
    public void WarmupAcrossManyBricksOfOneBar_MatchesSeries()
    {
        // one move makes more warmup results at one timestamp than the repeated-update guard allows
        DateTime start = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        List<Bar> bars = [
            new(start, 100m, 100m, 100m, 100m, 1m),
            new(start.AddDays(1), 250m, 250m, 250m, 250m, 1m),
            new(start.AddDays(2), 350m, 350m, 350m, 350m, 1m)];

        BarHub barHub = new();
        EmaHub ema = barHub.ToRenkoHub(1m).ToEmaHub(200);
        barHub.Add(bars);

        ema.IsFaulted.Should().BeFalse();
        ema.Results.Should().HaveCount(250);
        ema.Results.Should().Equal(bars.ToRenko(1m).ToEma(200));
    }

    [TestMethod]
    public void MoreBricksInOneBarThanTheCacheHolds_MatchesUnprunedChain()
    {
        DateTime start = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        decimal[] closes = [100m, 120m, 520m, 530m, 540m, 940m, 950m];
        List<Bar> bars = [.. closes.Select((c, i) => new Bar(start.AddDays(i), c, c, c, c, 1m))];

        BarHub barHub = new(CacheSize);
        RenkoHub renko = barHub.ToRenkoHub(1m);
        EmaHub ema = renko.ToEmaHub(5);
        IReadOnlyList<EmaResult> series = bars.ToRenko(1m).ToEma(5);

        barHub.Add(bars[0]);

        foreach (Bar bar in bars.Skip(1))
        {
            barHub.Add(bar);
            int made = series.Count(r => r.Timestamp <= bar.Timestamp);

            ema.Results.Should().HaveCount(renko.Results.Count);
            AssertTail(ema.Results, [.. series.Take(made)], $"after the close of {bar.Close}");
        }

        barHub.Rebuild();
        AssertTail(ema.Results, series, "after a rebuild");
    }

    [TestMethod]
    [DynamicData(nameof(SeriesChains))]
    public void MoreBricksInPrunedBarsThanTheCacheHolds_Restores(
        string name,
        Func<IBarProvider<IBar>, IReadOnlyList<ISeries>> attach,
        Func<IReadOnlyList<RenkoResult>, IReadOnlyList<ISeries>> toSeries)
    {
        ArgumentNullException.ThrowIfNull(attach);
        ArgumentNullException.ThrowIfNull(toSeries);

        // all of the bricks at one bar, then with one more brick at a later bar
        AssertRestores([100m, 520m, .. Enumerable.Repeat(520m, CacheSize + 10), 525m, 515m]);
        AssertRestores([100m, 520m, .. Enumerable.Repeat(521m, CacheSize + 10), 525m, 515m]);

        void AssertRestores(decimal[] closes)
        {
            DateTime start = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            List<Bar> bars = [.. closes.Select((c, i) => new Bar(start.AddDays(i), c, c, c, c, 1m))];

            BarHub source = new(CacheSize);
            IReadOnlyList<ISeries> uninterrupted = attach(source.ToRenkoHub(1m));
            source.Add(bars.SkipLast(2));
            uninterrupted.Count.Should().BeGreaterThan(CacheSize);

            BarHub target = new(CacheSize);
            IReadOnlyList<ISeries> restored = attach(target.ToRenkoHub(1m));
            target.RestoreSnapshot(source.CaptureSnapshot());

            // the restore ends with a prune, which the live chain leaves for its next brick
            AssertTail(restored, uninterrupted, $"{name} must match after a restore");

            foreach (Bar bar in bars.TakeLast(2))
            {
                source.Add(bar);
                target.Add(bar);
                restored.SequenceEqual(uninterrupted).Should().BeTrue($"{name} must match at the close of {bar.Close}");
            }

            AssertTail(restored, toSeries(bars.ToRenko(1m)), $"{name} must match the series");
        }
    }

    private static (BarHub Bars, RenkoHub Renko, IReadOnlyList<ISeries> Results) Build(
        decimal brickSize, Func<IBarProvider<IBar>, IReadOnlyList<ISeries>> attach, int? cacheSize)
    {
        BarHub barHub = new(cacheSize);
        RenkoHub renko = barHub.ToRenkoHub(brickSize);
        IReadOnlyList<ISeries> results = attach(renko);
        barHub.Add(Bars.Take(Total));
        return (barHub, renko, results);
    }

    private static DateTime LastPruned(IReadOnlyList<ISeries> pruned, IReadOnlyList<ISeries> unpruned)
        => unpruned.Count == pruned.Count ? DateTime.MinValue : unpruned[^(pruned.Count + 1)].Timestamp;

    private static void AssertTail(IReadOnlyList<ISeries> pruned, IReadOnlyList<ISeries> unpruned, string because)
    {
        pruned.Count.Should().BePositive(because);
        pruned.SequenceEqual(unpruned.TakeLast(pruned.Count)).Should().BeTrue(because);
    }
}
