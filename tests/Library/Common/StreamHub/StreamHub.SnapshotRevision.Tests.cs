// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class SnapshotRevision : TestBase
{
    public TestContext TestContext { get; set; } = null!;

    private static Bar Revise(Bar bar)
        => new(bar.Timestamp, bar.Open, bar.High + 1m, bar.Low, bar.Close + 0.5m, bar.Volume);

    /// <summary>
    /// Runs <paramref name="change"/> and asserts that it advanced the chain's revision.
    /// </summary>
    private static void Advances(BarHub barHub, string change, Action act)
    {
        long before = barHub.ChainRevision;
        act();
        barHub.ChainRevision.Should().BeGreaterThan(before, change);
    }

    /// <summary>
    /// Runs <paramref name="act"/> and asserts that it left the chain's revision as it was.
    /// </summary>
    private static void Keeps(BarHub barHub, string action, Action act)
    {
        long before = barHub.ChainRevision;
        act();
        barHub.ChainRevision.Should().Be(before, action);
    }

    [TestMethod]
    public void ChainRevision_EveryCacheChange_Advances()
    {
        IReadOnlyList<Bar> bars = Bars.Take(80).ToList();

        BarHub barHub = new(maxCacheSize: 60);
        RsiHub rsi = barHub.ToRsiHub(14);
        barHub.Add(bars.Take(40).ToList());

        Advances(barHub, "a new bar", () => barHub.Add(bars[40]));
        Advances(barHub, "a revised newest bar", () => barHub.Add(Revise(bars[40])));
        Advances(barHub, "a removed bar", () => barHub.RemoveAt(30));
        Advances(barHub, "a late bar inserted before the newest", () => barHub.Add(bars[30]));
        Advances(barHub, "a range removed", () => barHub.RemoveRange(bars[38].Timestamp, notify: true));
        Advances(barHub, "a subscribed hub rebuilt", rsi.Rebuild);
        Advances(barHub, "bars past the cache limit, pruning it", () => barHub.Add(bars.Skip(38).ToList()));

        byte[] snapshot = barHub.CaptureSnapshot();
        BarHub target = new(maxCacheSize: 60);
        target.ToRsiHub(14);
        Advances(target, "a restore", () => target.RestoreSnapshot(snapshot));
    }

    [TestMethod]
    public void ChainRevision_HubJoinsOrLeavesTheChain_Advances()
    {
        // a snapshot holds a record per hub, so an empty chain changes when a hub joins or leaves it
        BarHub barHub = new();
        RsiHub rsi = barHub.ToRsiHub(14);

        SmaHub? sma = null;
        Advances(barHub, "a hub subscribed after another", () => sma = rsi.ToSmaHub(5));
        sma.Should().NotBeNull();
        Advances(barHub, "a hub unsubscribed", sma.Unsubscribe);
        Advances(barHub, "a hub subscribed to the root", () => barHub.ToEmaHub(20));
    }

    [TestMethod]
    public void ChainRevision_NothingChanged_StaysTheSame()
    {
        IReadOnlyList<Bar> bars = Bars.Take(60).ToList();

        BarHub barHub = new();
        RsiHub rsi = barHub.ToRsiHub(14);
        barHub.Add(bars.ToList());

        Keeps(barHub, "reading results", () => _ = rsi.Results.Count + barHub.Results.Count);
        Keeps(barHub, "checking support", () => _ = barHub.SupportsSnapshots);
        Keeps(barHub, "a capture", () => _ = barHub.CaptureSnapshot());
        Keeps(barHub, "a bar equal to the cached one", () => barHub.Add(bars[^1]));
        Keeps(barHub, "a rejected restore", () => {
            Action restore = () => barHub.RestoreSnapshot("FQHS"u8);
            restore.Should().ThrowExactly<InvalidDataException>();
        });
        Keeps(barHub, "an observer that is not a hub", () => barHub.Subscribe(new NoOpObserver()).Dispose());
        Keeps(barHub, "another chain's change", () => {
            BarHub other = new();
            other.ToRsiHub(14);
            other.Add(bars.ToList());
        });
    }

    [TestMethod]
    public void ChainRevision_ChangesBeforeTheFirstRead_StartsAtOneAndCountsAfter()
    {
        IReadOnlyList<Bar> bars = Bars.Take(40).ToList();

        BarHub barHub = new(maxCacheSize: 30);
        RsiHub rsi = barHub.ToRsiHub(14);
        barHub.Add(bars.Take(35).ToList());

        rsi.ChainRevision.Should().Be(1, "a chain counts from its first read");
        barHub.ChainRevision.Should().Be(1);

        Advances(barHub, "a new bar after the first read", () => barHub.Add(bars[35]));
    }

    [TestMethod]
    public void ChainRevision_EveryHubInAChain_ReadsTheRootRevision()
    {
        BarHub barHub = new();
        RsiHub rsi = barHub.ToRsiHub(14);
        SmaHub sma = rsi.ToSmaHub(5);
        barHub.Add(Bars.Take(30).ToList());

        rsi.ChainRevision.Should().Be(barHub.ChainRevision);
        sma.ChainRevision.Should().Be(barHub.ChainRevision);
    }

    [TestMethod]
    public void StreamHubInterface_ReadsSupportAndRevision()
    {
        BarHub barHub = new();
        RsiHub rsi = barHub.ToRsiHub(14);
        barHub.Add(Bars.Take(30).ToList());

        IStreamHub<IBar, IBar> root = barHub;
        IStreamHub<IBar, RsiResult> subscribed = rsi;

        root.SupportsSnapshots.Should().BeTrue();
        subscribed.SupportsSnapshots.Should().BeFalse("a snapshot is taken from the root");
        root.ChainRevision.Should().Be(barHub.ChainRevision).And.BePositive();
        subscribed.ChainRevision.Should().Be(barHub.ChainRevision);
    }

    [TestMethod]
    public void Capture_WhileBarsArrive_RestoresToAnUninterruptedChain()
    {
        IReadOnlyList<Bar> bars = Bars.Take(400).ToList();
        const int maxCacheSize = 150;

        BarHub barHub = new(maxCacheSize);
        barHub.ToEmaHub(20);
        barHub.ToRsiHub(14).ToSmaHub(5);

        // a background saver captures only when the revision moved, while another thread adds bars;
        // the producer holds at its midpoint until the saver has captured a mid-stream snapshot,
        // so a fast producer cannot finish before the saver captures more than once
        List<byte[]> snapshots = [];
        using ManualResetEventSlim midStreamCaptured = new();
        int midpoint = bars.Count / 2;
        long subscribed = barHub.ChainRevision;
        using Task producer = Task.Run(() => {
            for (int i = 0; i < bars.Count; i++)
            {
                if (i == midpoint)
                {
                    midStreamCaptured.Wait(TestContext.CancellationToken);
                }

                barHub.Add(bars[i]);
            }
        }, TestContext.CancellationToken);

        long saved = -1;
        while (!producer.IsCompleted)
        {
            long revision = barHub.ChainRevision;
            if (revision != saved)
            {
                snapshots.Add(barHub.CaptureSnapshot());
                saved = revision;

                if (revision > subscribed)
                {
                    midStreamCaptured.Set();
                }
            }
        }

        producer.Wait(TestContext.CancellationToken);
        if (barHub.ChainRevision != saved)
        {
            snapshots.Add(barHub.CaptureSnapshot());
        }

        snapshots.Should().HaveCountGreaterThan(1);

        foreach (byte[] snapshot in snapshots)
        {
            BarHub restored = new(maxCacheSize);
            EmaHub ema = restored.ToEmaHub(20);
            SmaHub smaOfRsi = restored.ToRsiHub(14).ToSmaHub(5);
            restored.RestoreSnapshot(snapshot);

            // the uninterrupted chain, fed up to the captured bar
            int captured = restored.Results.Count == 0
                ? 0
                : bars.ToList().FindIndex(b => b.Timestamp == restored.Results[^1].Timestamp) + 1;

            BarHub uninterrupted = new(maxCacheSize);
            EmaHub expectedEma = uninterrupted.ToEmaHub(20);
            SmaHub expectedSmaOfRsi = uninterrupted.ToRsiHub(14).ToSmaHub(5);
            uninterrupted.Add(bars.Take(captured).ToList());

            ema.Results.Should().Equal(expectedEma.Results);
            smaOfRsi.Results.Should().Equal(expectedSmaOfRsi.Results);

            // and both keep streaming to the same results
            restored.Add(bars.Skip(captured).ToList());
            uninterrupted.Add(bars.Skip(captured).ToList());

            ema.Results.Should().Equal(expectedEma.Results);
            smaOfRsi.Results.Should().Equal(expectedSmaOfRsi.Results);
        }
    }

    private sealed class NoOpObserver : IStreamObserver<IBar>
    {
        public bool IsSubscribed => true;

        public void Unsubscribe()
        {
        }

        public void OnAdd(IBar item, bool notify, int? indexHint)
        {
        }

        public void OnRebuild(DateTime fromTimestamp)
        {
        }

        public void OnPrune(DateTime toTimestamp)
        {
        }

        public void OnError(Exception exception)
        {
        }

        public void OnCompleted()
        {
        }
    }
}
