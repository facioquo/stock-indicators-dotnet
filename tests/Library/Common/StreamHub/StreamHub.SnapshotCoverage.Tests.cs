// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

/// <summary>
/// Every stream hub, restored from a chain snapshot's bytes, matches a chain that never stopped:
/// right after the restore, through corrections at the newest bar, partway into the cache and at
/// the cache head, and as more bars arrive, pruned or not.
/// </summary>
/// <remarks>
/// The rows are the prune harness's, in <see cref="PrunedCorrection.Hubs"/>, so a new stream hub
/// joins both, plus the aggregators and the trade tick root, which that harness leaves out.
/// A hub without snapshot support yet is listed in <see cref="Unsupported"/>.
/// </remarks>
[TestClass]
public class SnapshotCoverage : TestBase
{
    private const int CacheSize = 150;
    private const int Total = 400;
    private const int LaterBars = 5;

    // hubs that cannot be captured yet; a supported hub listed here fails
    private static readonly HashSet<string> Unsupported = [];

    public static IEnumerable<object[]> Aggregators => [
        ["BarAggregator", static (BarHub s) => s.ToBarAggregatorHub(BarInterval.Week).Results],
        ["BarAggregator, filled", static (BarHub s) => s.ToBarAggregatorHub(BarInterval.Week, GapFillMode.ForwardFill).Results],
        ["BarAggregator, interpolated", static (BarHub s) => s.ToBarAggregatorHub(BarInterval.Week, GapFillMode.Interpolate).Results],
        ["BarAggregator > EMA", static (BarHub s) => s.ToBarAggregatorHub(BarInterval.Week).ToEmaHub(5).Results],
        ["Renko > EMA", static (BarHub s) => s.ToRenkoHub(2.5m).ToEmaHub(5).Results]];

    public static IEnumerable<object[]> TickHubs => [
        ["TradeTickHub", static (TradeTickHub s) => s.Results],
        ["TradeTickAggregator", static (TradeTickHub s) => s.ToTradeTickAggregatorHub(TimeSpan.FromMinutes(5)).Results],
        ["TradeTickAggregator, interpolated", static (TradeTickHub s) => s.ToTradeTickAggregatorHub(TimeSpan.FromMinutes(5), GapFillMode.Interpolate).Results],
        ["TradeTickAggregator > EMA", static (TradeTickHub s) => s.ToTradeTickAggregatorHub(TimeSpan.FromMinutes(5)).ToEmaHub(5).Results]];

    [TestMethod]
    [DynamicData(nameof(PrunedCorrection.Hubs), typeof(PrunedCorrection))]
    [DynamicData(nameof(Aggregators))]
    public void Restore_Pruned_MatchesAnUninterruptedChain(string name, Func<BarHub, IReadOnlyList<ISeries>> attach)
        => AssertRestore(name, attach, CacheSize);

    [TestMethod]
    [DynamicData(nameof(PrunedCorrection.Hubs), typeof(PrunedCorrection))]
    [DynamicData(nameof(Aggregators))]
    public void Restore_Unpruned_MatchesAnUninterruptedChain(string name, Func<BarHub, IReadOnlyList<ISeries>> attach)
        => AssertRestore(name, attach, null);

    [TestMethod]
    [DynamicData(nameof(PrunedCorrection.Hubs), typeof(PrunedCorrection))]
    [DynamicData(nameof(Aggregators))]
    public void Restore_PrunedThenEmptied_MatchesAnUninterruptedChain(string name, Func<BarHub, IReadOnlyList<ISeries>> attach)
    {
        // emptied by index or by timestamp, a hub keeps its results from before the cache
        AssertEmptiedRestore(name, attach, static hub => hub.RemoveRange(0, notify: true));
        AssertEmptiedRestore(name, attach, static hub => hub.RemoveRange(hub.Cache[0].Timestamp, notify: true));
    }

    internal static void AssertEmptiedRestore(string name, Func<BarHub, IReadOnlyList<ISeries>> attach, Action<BarHub> empty)
    {
        ArgumentNullException.ThrowIfNull(attach);

        List<Bar> bars = [.. Bars.Take(Total + LaterBars)];

        BarHub uninterruptedBars = new(CacheSize);
        IReadOnlyList<ISeries> uninterrupted = attach(uninterruptedBars);
        uninterruptedBars.Add(bars.Take(Total).ToList());
        empty(uninterruptedBars);
        uninterruptedBars.Cache.Should().BeEmpty();

        if (Unsupported.Contains(name))
        {
            return;
        }

        BarHub restoredBars = new(CacheSize);
        IReadOnlyList<ISeries> restored = attach(restoredBars);
        restoredBars.RestoreSnapshot(uninterruptedBars.CaptureSnapshot());

        AssertSame("after restore");

        // the state from before the cache is all a hub has to continue from
        foreach (Bar bar in bars.Skip(Total))
        {
            uninterruptedBars.Add(bar);
            restoredBars.Add(bar);
            AssertSame($"at {bar.Timestamp:d}");
        }

        void AssertSame(string when)
            => restored.SequenceEqual(uninterrupted).Should().BeTrue($"{name} must match {when}");
    }

    [TestMethod]
    [DynamicData(nameof(PrunedCorrection.Hubs), typeof(PrunedCorrection))]
    [DynamicData(nameof(Aggregators))]
    public void Capture_EmptiedThenGivenOlderBars_IsRefusedOrRestores(string name, Func<BarHub, IReadOnlyList<ISeries>> attach)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(attach);

        BarHub source = new(CacheSize);
        IReadOnlyList<ISeries> expected = attach(source);
        source.Add(Bars.Take(Total).ToList());
        source.RemoveRange(0, notify: true);

        // starts inside the pruned history, and ends once newer bars have replaced it
        List<Bar> older = [.. Bars.Skip(200).Take(300)];
        int refused = 0;
        int restored = 0;

        for (int i = 0; i < older.Count; i++)
        {
            source.Add(older[i]);

            if (i % 10 != 0 && i != older.Count - 1)
            {
                continue;
            }

            byte[] snapshot;

            try
            {
                snapshot = source.CaptureSnapshot();
            }
            catch (InvalidOperationException ex)
            {
                ex.Message.Should().Contain("emptied and then given items from its pruned history");
                refused++;
                continue;
            }

            BarHub target = new(CacheSize);
            IReadOnlyList<ISeries> actual = attach(target);
            target.RestoreSnapshot(snapshot);
            actual.SequenceEqual(expected).Should().BeTrue($"{name} must match at {older[i].Timestamp:d}");
            restored++;
        }

        refused.Should().BePositive(name);

        // Renko still holds bricks from before it was emptied, ahead of older ones
        if (!name.StartsWith("Renko", StringComparison.Ordinal))
        {
            restored.Should().BePositive(name);
        }
    }

    internal static void AssertRestore(string name, Func<BarHub, IReadOnlyList<ISeries>> attach, int? cacheSize)
    {
        ArgumentNullException.ThrowIfNull(attach);

        List<Bar> bars = [.. Bars.Take(Total + LaterBars)];
        int split = cacheSize is null ? 300 : Total;

        BarHub uninterruptedBars = new(cacheSize);
        IReadOnlyList<ISeries> uninterrupted = attach(uninterruptedBars);
        uninterruptedBars.Add(bars.Take(split).ToList());

        if (Unsupported.Contains(name))
        {
            uninterruptedBars.SupportsSnapshots.Should().BeFalse($"{name} is listed as unsupported");
            return;
        }

        uninterruptedBars.SupportsSnapshots.Should().BeTrue(name);

        BarHub restoredBars = new(cacheSize);
        IReadOnlyList<ISeries> restored = attach(restoredBars);
        restoredBars.RestoreSnapshot(uninterruptedBars.CaptureSnapshot());

        AssertSame("after restore");

        int count = uninterruptedBars.Cache.Count;
        foreach ((string label, int index) in new[] { ("newest", count - 1), ("middle", count / 2), ("head", 0) })
        {
            Bar target = (Bar)uninterruptedBars.Cache[index];
            Bar revised = target with {
                High = target.High * 1.02m,
                Close = target.Close * 1.01m,
                Volume = target.Volume * 1.1m
            };

            uninterruptedBars.Add(revised);
            restoredBars.Add(revised);
            AssertSame($"{label} correction");
        }

        uninterruptedBars.Add(bars.Skip(split).ToList());
        restoredBars.Add(bars.Skip(split).ToList());

        AssertSame("after more bars");
        restoredBars.CaptureSnapshot().Should().Equal(uninterruptedBars.CaptureSnapshot(), name);

        void AssertSame(string when)
            => restored.SequenceEqual(uninterrupted).Should().BeTrue($"{name} must match {when}");
    }

    [TestMethod]
    [DynamicData(nameof(TickHubs))]
    public void Restore_TickChain_Pruned_MatchesAnUninterruptedChain(string name, Func<TradeTickHub, IReadOnlyList<ISeries>> attach)
        => AssertTickRestore(name, attach, CacheSize);

    [TestMethod]
    [DynamicData(nameof(TickHubs))]
    public void Restore_TickChain_Unpruned_MatchesAnUninterruptedChain(string name, Func<TradeTickHub, IReadOnlyList<ISeries>> attach)
        => AssertTickRestore(name, attach, null);

    [TestMethod]
    [DynamicData(nameof(TickHubs))]
    public void Restore_TickChain_SharedTimestamps_Pruned_MatchesAnUninterruptedChain(string name, Func<TradeTickHub, IReadOnlyList<ISeries>> attach)
    {
        AssertTickRestore(name, attach, CacheSize, Ticks(Total + LaterBars, SharedTrades, withIds: true));
        AssertTickRestore($"{name}, no execution IDs", attach, CacheSize, Ticks(Total + LaterBars, SharedTrades, withIds: false));
    }

    [TestMethod]
    [DynamicData(nameof(TickHubs))]
    public void Restore_TickChain_SharedTimestamps_Unpruned_MatchesAnUninterruptedChain(string name, Func<TradeTickHub, IReadOnlyList<ISeries>> attach)
    {
        AssertTickRestore(name, attach, null, Ticks(Total + LaterBars, SharedTrades, withIds: true));
        AssertTickRestore($"{name}, no execution IDs", attach, null, Ticks(Total + LaterBars, SharedTrades, withIds: false));
    }

    private static void AssertTickRestore(
        string name, Func<TradeTickHub, IReadOnlyList<ISeries>> attach, int? cacheSize, List<TradeTick>? ticks = null)
    {
        ArgumentNullException.ThrowIfNull(attach);

        ticks ??= Ticks(Total + LaterBars);
        int split = cacheSize is null ? 300 : Total;

        TradeTickHub uninterruptedTicks = new(cacheSize);
        IReadOnlyList<ISeries> uninterrupted = attach(uninterruptedTicks);
        AddEach(uninterruptedTicks, ticks.Take(split));

        TradeTickHub restoredTicks = new(cacheSize);
        IReadOnlyList<ISeries> restored = attach(restoredTicks);
        restoredTicks.RestoreSnapshot(uninterruptedTicks.CaptureSnapshot());

        AssertSame("after restore");

        int count = uninterruptedTicks.Cache.Count;
        foreach ((string label, int index) in new[] { ("newest", count - 1), ("middle", count / 2), ("head", 0) })
        {
            TradeTick target = (TradeTick)uninterruptedTicks.Cache[index];
            TradeTick revised = target with { Price = target.Price * 1.01m, Volume = target.Volume * 1.1m };

            uninterruptedTicks.Add(revised);
            restoredTicks.Add(revised);
            AssertSame($"{label} correction");
        }

        // a repeat of an execution that may be older than the cache head is still a repeat
        TradeTick repeat = ticks[2] with { Timestamp = ticks[split - 1].Timestamp.AddSeconds(1) };
        uninterruptedTicks.Add(repeat);
        restoredTicks.Add(repeat);
        AssertSame("repeated execution");

        AddEach(uninterruptedTicks, ticks.Skip(split));
        AddEach(restoredTicks, ticks.Skip(split));

        AssertSame("after more ticks");
        restoredTicks.CaptureSnapshot().Should().Equal(uninterruptedTicks.CaptureSnapshot(), name);

        void AssertSame(string when)
            => restored.SequenceEqual(uninterrupted).Should().BeTrue($"{name} must match {when}");

        static void AddEach(TradeTickHub hub, IEnumerable<TradeTick> items)
        {
            foreach (TradeTick tick in items)
            {
                hub.Add(tick);
            }
        }
    }

    // trades at each timestamp in the shared-timestamp cases
    private const int SharedTrades = 3;

    // a minute apart from the bars' closes, with a quiet gap now and then for the gap fills;
    // the trades at one timestamp differ in price and volume, so none repeats another
    private static List<TradeTick> Ticks(int count, int tradesPerTimestamp = 1, bool withIds = true)
    {
        DateTime open = new(2024, 1, 2, 9, 30, 0, DateTimeKind.Utc);
        List<TradeTick> ticks = [];
        int minute = 0;

        for (int i = 0; i < count; i++)
        {
            int slot = i / tradesPerTimestamp;

            if (i % tradesPerTimestamp == 0)
            {
                minute += slot % 37 == 0 ? 12 : 1;
            }

            IBar bar = Bars[i];
            ticks.Add(new TradeTick(open.AddMinutes(minute), bar.Close, bar.Volume, withIds ? $"x{i}" : null));
        }

        return ticks;
    }
}
