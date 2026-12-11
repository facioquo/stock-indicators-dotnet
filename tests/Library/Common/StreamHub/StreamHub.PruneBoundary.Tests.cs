namespace Observables;

/// <summary>
/// Pins the prune boundary a hub keeps so a rollback to the head of a pruned
/// cache rebuilds exactly: the pruned items and results it reads through
/// <c>ProviderAt</c> and <c>ResultAt</c>, the pruned count that keeps warmup
/// positions stable, and the state it folds in through <c>AdvanceBoundary</c>.
/// </summary>
[TestClass]
public class PruneBoundary : TestBase
{
    private const int Total = 120;
    private const int SmallCache = 30;

    [TestMethod]
    public void ResultAt_HeadCorrectionAfterPrune_MatchesOracle()
        => AssertHeadCorrectionMatchesOracle(static source => new RunningSumHub(source));

    [TestMethod]
    public void ProviderAt_HeadCorrectionAfterPrune_MatchesOracle()
        => AssertHeadCorrectionMatchesOracle(static source => new WindowSumHub(source, 5));

    [TestMethod]
    public void AdvanceBoundary_HeadCorrectionAfterPrune_MatchesOracle()
        => AssertHeadCorrectionMatchesOracle(static source => new StatefulSumHub(source));

    [TestMethod]
    public void AdvanceBoundary_MidCacheCorrectionAfterPrune_MatchesOracle()
        => AssertCorrectionMatchesOracle(static source => new StatefulSumHub(source), cacheOffset: 12);

    [TestMethod]
    public void ChainedHubs_HeadCorrectionAfterPrune_MatchesOracle()

        // the downstream hub records its boundary from the upstream hub's
        // results, so the upstream must still hold them when it notifies
        => AssertHeadCorrectionMatchesOracle(static source => new RunningSumHub(new RunningSumHub(source)));

    [TestMethod]
    public void ProviderPrunedCount_CountsPrunedProviderItems()
    {
        BarHub source = new(maxCacheSize: SmallCache);
        RunningSumHub hub = new(source);

        source.Add(Bars.Take(Total));

        hub.PrunedCount.Should().Be(Total - source.Results.Count);
        hub.Results.Should().HaveCount(source.Results.Count);

        source.EndTransmission();
    }

    [TestMethod]
    public void ProviderPrunedCount_ProviderKeepsItsCache_CountsOnlyRemovedItems()
    {
        // Renko keeps its bricks when its bar provider prunes, so a hub after
        // it counts only the bricks Renko removes itself
        IReadOnlyList<Bar> bars = Bars.Take(Total * 2).ToList();

        BarHub source = new(maxCacheSize: SmallCache);
        RenkoHub renko = source.ToRenkoHub(1m);
        RunningSumHub hub = new(renko);
        source.Add(bars);

        BarHub unpruned = new();
        RenkoHub allBricks = unpruned.ToRenkoHub(1m);
        unpruned.Add(bars);

        long removed = allBricks.Results.Count - renko.Results.Count;
        removed.Should().BePositive("the test needs Renko to prune its own bricks");
        hub.PrunedCount.Should().Be(removed);

        source.EndTransmission();
        unpruned.EndTransmission();
    }

    [TestMethod]
    public void ProviderAt_BeforeAnyPrune_HasNoBoundary()
    {
        BarHub source = new(maxCacheSize: SmallCache);
        RunningSumHub hub = new(source);

        source.Add(Bars.Take(10));

        hub.HasPrior(0).Should().BeFalse();
        hub.PrunedCount.Should().Be(0);

        Action read = () => hub.PriorAt(-1);
        read.Should().Throw<ArgumentOutOfRangeException>();

        source.EndTransmission();
    }

    [TestMethod]
    public void BoundaryDepth_KeepsOnlyTheNewestPrunedItems()
    {
        BarHub source = new(maxCacheSize: SmallCache);
        WindowSumHub hub = new(source, 5);

        source.Add(Bars.Take(Total));

        // the window reads 4 items back, so the boundary keeps the newest 4 pruned bars
        IReadOnlyList<Bar> pruned = Bars.Take(Total - source.Results.Count).ToList();
        for (int back = 1; back <= 4; back++)
        {
            hub.InputAt(-back).Timestamp.Should().Be(pruned[^back].Timestamp);
        }

        hub.HasInput(-5).Should().BeFalse();

        source.EndTransmission();
    }

    [TestMethod]
    public void BoundaryRing_MoreItemsThanCapacity_KeepsTheNewest()
    {
        BoundaryRing<int> ring = new(3);

        for (int i = 1; i <= 7; i++)
        {
            ring.Add(i);
        }

        ring.Count.Should().Be(3);
        ring.FromEnd(1).Should().Be(7);
        ring.FromEnd(2).Should().Be(6);
        ring.FromEnd(3).Should().Be(5);
    }

    [TestMethod]
    public void BoundaryRing_FromEndOutOfRange_Throws()
    {
        BoundaryRing<int> ring = new(3);
        ring.Add(1);
        ring.Add(2);

        ring.Invoking(static r => r.FromEnd(0)).Should().Throw<ArgumentOutOfRangeException>();
        ring.Invoking(static r => r.FromEnd(3)).Should().Throw<ArgumentOutOfRangeException>();
        ring.FromEnd(2).Should().Be(1);
    }

    private static void AssertHeadCorrectionMatchesOracle(
        Func<BarHub, StreamHub<IReusable, ProbeResult>> attach)
        => AssertCorrectionMatchesOracle(attach, cacheOffset: 0);

    /// <summary>
    /// Streams all bars into a pruning hub, corrects the bar at
    /// <paramref name="cacheOffset"/> in the retained cache, and compares the
    /// results with a hub fed the corrected bars in order.
    /// </summary>
    private static void AssertCorrectionMatchesOracle(
        Func<BarHub, StreamHub<IReusable, ProbeResult>> attach,
        int cacheOffset)
    {
        IReadOnlyList<Bar> originals = Bars.Take(Total).ToList();

        BarHub subjectSource = new(maxCacheSize: SmallCache);
        StreamHub<IReusable, ProbeResult> subject = attach(subjectSource);
        subjectSource.Add(originals);

        Bar target = (Bar)subjectSource.Results[cacheOffset];
        int index = originals.ToList().FindIndex(b => b.Timestamp == target.Timestamp);

        Bar corrected = target with { Close = target.Close * 1.05m };
        subjectSource.Add(corrected);

        List<Bar> correctedSequence = [.. originals];
        correctedSequence[index] = corrected;

        BarHub oracleSource = new(maxCacheSize: SmallCache);
        StreamHub<IReusable, ProbeResult> oracle = attach(oracleSource);
        oracleSource.Add(correctedSequence);

        subject.Results.Should().HaveCount(oracle.Results.Count);
        subject.Results.Should().Equal(oracle.Results);

        subjectSource.EndTransmission();
        oracleSource.EndTransmission();
    }

    internal sealed record ProbeResult(DateTime Timestamp, double? Sum) : IReusable
    {
        public double Value => Sum ?? double.NaN;
    }

    /// <summary>
    /// Cumulative probe: each result adds the input to the prior result.
    /// </summary>
    private sealed class RunningSumHub : ChainHub<IReusable, ProbeResult>
    {
        internal RunningSumHub(IChainProvider<IReusable> provider) : base(provider)
        {
            Name = "RUNNING-SUM";
            KeepPruneBoundary(1);
            Reinitialize();
        }

        internal long PrunedCount => ProviderPrunedCount;

        internal bool HasPrior(int index) => HasResultAt(index - 1);

        internal ProbeResult PriorAt(int index) => ResultAt(index);

        protected override (ProbeResult result, int index) ToIndicator(IReusable item, int? indexHint)
        {
            int i = indexHint ?? ProviderCache.IndexOf(item, true);
            double prior = HasResultAt(i - 1) ? ResultAt(i - 1).Value : 0;
            return (new ProbeResult(item.Timestamp, prior + item.Value), i);
        }
    }

    /// <summary>
    /// Windowed probe: sums the inputs in a lookback window, null during warmup.
    /// </summary>
    private sealed class WindowSumHub : ChainHub<IReusable, ProbeResult>
    {
        private readonly int _lookback;

        internal WindowSumHub(IChainProvider<IReusable> provider, int lookback) : base(provider)
        {
            _lookback = lookback;
            Name = $"WINDOW-SUM({lookback})";
            ValidateCacheSize(lookback, Name);
            KeepPruneBoundary(lookback - 1);
            Reinitialize();
        }

        internal IReusable InputAt(int index) => ProviderAt(index);

        internal bool HasInput(int index) => HasProviderAt(index);

        protected override (ProbeResult result, int index) ToIndicator(IReusable item, int? indexHint)
        {
            int i = indexHint ?? ProviderCache.IndexOf(item, true);

            if (i + ProviderPrunedCount < _lookback - 1)
            {
                return (new ProbeResult(item.Timestamp, null), i);
            }

            double sum = 0;
            for (int p = i - _lookback + 1; p <= i; p++)
            {
                sum += ProviderAt(p).Value;
            }

            return (new ProbeResult(item.Timestamp, sum), i);
        }
    }

    /// <summary>
    /// Stateful probe: keeps its running total in a field, rebuilt by replay,
    /// so its rollback depends on the boundary state it folds in.
    /// </summary>
    private sealed class StatefulSumHub : ChainHub<IReusable, ProbeResult>
    {
        private double _sum;
        private double _boundarySum;

        internal StatefulSumHub(IChainProvider<IReusable> provider) : base(provider)
        {
            Name = "STATEFUL-SUM";
            Reinitialize();
        }

        protected override (ProbeResult result, int index) ToIndicator(IReusable item, int? indexHint)
        {
            int i = indexHint ?? ProviderCache.IndexOf(item, true);
            _sum += item.Value;
            return (new ProbeResult(item.Timestamp, _sum), i);
        }

        protected override void RollbackState(int restoreIndex)
        {
            _sum = _boundarySum;
            for (int p = 0; p <= restoreIndex; p++)
            {
                _sum += ProviderCache[p].Value;
            }
        }

        private protected override void AdvanceBoundary(int providerCount)
        {
            for (int p = 0; p < providerCount; p++)
            {
                _boundarySum += ProviderCache[p].Value;
            }
        }
    }
}
