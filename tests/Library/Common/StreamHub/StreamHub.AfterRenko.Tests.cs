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

    [TestMethod]
    public void EmaAfterRenko_Pruned_MatchesSeries()
    {
        foreach (decimal brickSize in BrickSizes)
        {
            (BarHub _, RenkoHub renko, IReadOnlyList<ISeries> ema) = Build(brickSize, static s => s.ToEmaHub(5).Results, CacheSize);

            IReadOnlyList<EmaResult> series = Bars.Take(Total).ToList().ToRenko(brickSize).ToEma(5);

            ema.Should().HaveCount(renko.Results.Count);
            ema.Should().Equal(series.TakeLast(ema.Count));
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
