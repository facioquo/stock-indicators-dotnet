// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Time.Testing;

namespace Observables;

[TestClass]
public class Persistence(TestContext testContext) : TestBase
{
    private const string Stream = "MSFT:1d";
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    private static IReadOnlyList<Bar> History => Bars.Take(300).ToList();

    /// <summary>
    /// A chain of a root, an EMA, and an SMA of RSI, as an app builds it at every start.
    /// </summary>
    private sealed class Chain
    {
        public Chain(int maxCacheSize = 150, int emaPeriods = 20)
        {
            Root = new BarHub(maxCacheSize);
            Ema = Root.ToEmaHub(emaPeriods);
            SmaOfRsi = Root.ToRsiHub(14).ToSmaHub(5);
        }

        public BarHub Root { get; }

        public EmaHub Ema { get; }

        public SmaHub SmaOfRsi { get; }

        public void ShouldMatch(Chain expected)
        {
            Root.Results.Should().Equal(expected.Root.Results);
            Ema.Results.IsExactly(expected.Ema.Results);
            SmaOfRsi.Results.IsExactly(expected.SmaOfRsi.Results);
        }
    }

    [TestMethod]
    public async Task PersistAsync_NothingSaved_StartsCold()
    {
        MemoryStore store = new();
        Chain chain = new();

        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);

        persistence.Restored.Should().BeFalse();
        persistence.ResumeAfter.Should().BeNull();
        persistence.RestoreRejection.Should().BeNull();
        persistence.Stream.Should().Be(Stream);
        store.Loads.Should().Be(1);
    }

    [TestMethod]
    public async Task PersistAsync_AfterAStop_ResumesAsAnUninterruptedChain()
    {
        IReadOnlyList<Bar> bars = History;
        MemoryStore store = new();

        Chain first = new();
        ChainPersistence persistence = await first.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using (persistence.ConfigureAwait(true))
        {
            first.Root.Add(bars.Take(200).ToList());
        }

        store.Records.Should().ContainSingle();

        Chain restarted = new();
        ChainPersistence resumed = await restarted.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposeResumed = resumed.ConfigureAwait(true);

        resumed.Restored.Should().BeTrue();
        resumed.ResumeAfter.Should().Be(bars[199].Timestamp);

        // the source replays from the resume point on, the restored bar included
        int resumeAt = bars.ToList().FindIndex(b => b.Timestamp == resumed.ResumeAfter);
        restarted.Root.Add(bars.Skip(resumeAt).ToList());

        Chain uninterrupted = new();
        uninterrupted.Root.Add(bars.ToList());

        restarted.ShouldMatch(uninterrupted);
    }

    [TestMethod]
    public async Task PersistAsync_PrunedChainWithNoBarsLeft_ReportsRestored()
    {
        IReadOnlyList<Bar> bars = History;
        MemoryStore store = new();

        Chain first = new();
        ChainPersistence persistence = await first.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using (persistence.ConfigureAwait(true))
        {
            first.Root.Add(bars.Take(200).ToList());
            first.Root.RemoveRange(bars[50].Timestamp, notify: true);
        }

        first.Root.Results.Should().BeEmpty();

        Chain restarted = new();
        ChainPersistence resumed = await restarted.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposeResumed = resumed.ConfigureAwait(true);

        resumed.Restored.Should().BeTrue();
        resumed.ResumeAfter.Should().Be(bars[49].Timestamp, "it is the newest bar the chain pruned");

        // the bar at the resume point is already counted, and an empty hub would take it again
        restarted.Root.Add(bars.Skip(50).ToList());

        Chain uninterrupted = new();
        uninterrupted.Root.Add(bars.ToList());

        restarted.ShouldMatch(uninterrupted);
    }

    [TestMethod]
    public async Task Saver_ChainChanged_SavesOnTheInterval()
    {
        IReadOnlyList<Bar> bars = History;
        FakeTimeProvider time = new();
        MemoryStore store = new();
        Chain chain = new();

        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, Options(time), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);

        chain.Root.Add(bars.Take(100).ToList());
        time.Advance(Interval);
        WaitUntil(() => store.Saves == 1);

        chain.Root.Add(bars.Skip(100).Take(10).ToList());
        WaitUntil(() => Advanced(time, () => store.Saves == 2));

        Chain restored = new();
        restored.Root.RestoreSnapshot(store.Records.Values.Single());
        restored.Root.Results[^1].Timestamp.Should().Be(bars[109].Timestamp);
    }

    [TestMethod]
    public async Task Saver_ChainUnchanged_SkipsTheSave()
    {
        MemoryStore store = new();
        Chain chain = new();

        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);

        await persistence.FlushAsync(testContext.CancellationToken).ConfigureAwait(true);
        store.Saves.Should().Be(0, "an empty chain that was never changed has nothing to save");

        chain.Root.Add(History.Take(50).ToList());
        await persistence.FlushAsync(testContext.CancellationToken).ConfigureAwait(true);
        await persistence.FlushAsync(testContext.CancellationToken).ConfigureAwait(true);
        chain.Root.Add(History[49]);
        await persistence.FlushAsync(testContext.CancellationToken).ConfigureAwait(true);

        store.Saves.Should().Be(1, "only the first flush followed a change");
    }

    [TestMethod]
    public async Task Saver_StoreFails_ReportsRetriesAndNeverFaultsTheChain()
    {
        IReadOnlyList<Bar> bars = History;
        FakeTimeProvider time = new();
        MemoryStore store = new() { FailSaves = 1 };
        ConcurrentQueue<Exception> reported = new();
        Chain chain = new();

        ChainPersistenceOptions options = Options(time) with { SaveFailed = reported.Enqueue };
        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, options, testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);

        chain.Root.Add(bars.Take(100).ToList());
        time.Advance(Interval);
        WaitUntil(() => !reported.IsEmpty);

        reported.Single().Should().BeOfType<IOException>();
        persistence.LastSaveError.Should().BeSameAs(reported.Single());

        // the chain keeps streaming, and the next interval saves it
        chain.Root.Add(bars.Skip(100).Take(5).ToList());
        chain.Ema.Results.Should().HaveCount(105);

        WaitUntil(() => Advanced(time, () => store.Saves == 1));
        WaitUntil(() => persistence.LastSaveError is null);
    }

    [TestMethod]
    public async Task DisposeAsync_UnsavedChanges_SavesThem()
    {
        MemoryStore store = new();
        Chain chain = new();

        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        chain.Root.Add(History.Take(80).ToList());
        await persistence.FlushAsync(testContext.CancellationToken).ConfigureAwait(true);
        chain.Root.Add(History.Skip(80).Take(20).ToList());
        await persistence.DisposeAsync().ConfigureAwait(true);
        await persistence.DisposeAsync().ConfigureAwait(true);

        store.Saves.Should().Be(2);

        Chain restored = new();
        restored.Root.RestoreSnapshot(store.Records.Values.Single());
        restored.Root.Results[^1].Timestamp.Should().Be(History[99].Timestamp);

        Func<Task> flush = () => persistence.FlushAsync(testContext.CancellationToken);
        await flush.Should().ThrowExactlyAsync<ObjectDisposedException>().ConfigureAwait(true);
    }

    [TestMethod]
    public async Task PersistAsync_AfterACrash_LosesOnlyWhatChangedSinceTheLastSave()
    {
        IReadOnlyList<Bar> bars = History;
        MemoryStore store = new();
        Chain chain = new();

        ChainPersistence crashed = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        chain.Root.Add(bars.Take(150).ToList());
        await crashed.FlushAsync(testContext.CancellationToken).ConfigureAwait(true);
        chain.Root.Add(bars.Skip(150).Take(30).ToList());

        // a crash never disposes: a new process sees only what the store held at that point
        MemoryStore afterCrash = store.Copy();
        await crashed.DisposeAsync().ConfigureAwait(true);

        Chain restarted = new();
        ChainPersistence resumed = await restarted.Root.PersistAsync(afterCrash, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposeResumed = resumed.ConfigureAwait(true);

        resumed.ResumeAfter.Should().Be(bars[149].Timestamp);
        restarted.Root.Add(bars.Skip(149).ToList());

        Chain uninterrupted = new();
        uninterrupted.Root.Add(bars.ToList());
        restarted.ShouldMatch(uninterrupted);
    }

    [TestMethod]
    public async Task PersistAsync_RecordUnreadable_StartsEmptyAndReplacesIt()
    {
        MemoryStore store = new();
        store.Records[Stream] = [.. "FQHS"u8, 99];

        Chain chain = new();
        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using (persistence.ConfigureAwait(true))
        {
            persistence.Restored.Should().BeFalse();
            persistence.RestoreRejection.Should().NotBeNull();
            persistence.RestoreRejection.Message.Should().Contain("format 99");
            chain.Root.Results.Should().BeEmpty();
            chain.Root.Add(History.Take(60).ToList());
        }

        Chain restarted = new();
        ChainPersistence resumed = await restarted.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposeResumed = resumed.ConfigureAwait(true);
        resumed.RestoreRejection.Should().BeNull();
        resumed.ResumeAfter.Should().Be(History[59].Timestamp);
    }

    [TestMethod]
    public async Task PersistAsync_ChainWithOtherHubs_RestoresTheRestAndNamesWhatChanged()
    {
        IReadOnlyList<Bar> bars = History;
        MemoryStore store = new();

        Chain first = new(emaPeriods: 20);
        ChainPersistence persistence = await first.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using (persistence.ConfigureAwait(true))
        {
            first.Root.Add(bars.Take(250).ToList());
            persistence.AddedHubs.Should().BeEmpty();
            persistence.RemovedHubs.Should().BeEmpty();
        }

        Chain changed = new(emaPeriods: 21);
        ObvHub obv = changed.Root.ToObvHub();
        ChainPersistence resumed = await changed.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using (resumed.ConfigureAwait(true))
        {
            resumed.Restored.Should().BeTrue();
            resumed.RestoreRejection.Should().BeNull();
            resumed.ResumeAfter.Should().Be(bars[249].Timestamp);
            resumed.AddedHubs.Should().Equal("BARS/EMA(21)", "BARS/OBV");
            resumed.RemovedHubs.Should().Equal("BARS/EMA(20)");

            changed.Root.Add(bars.Skip(249).ToList());
        }

        Chain uninterrupted = new();
        uninterrupted.Root.Add(bars.ToList());
        changed.Root.Results.Should().Equal(uninterrupted.Root.Results);
        changed.SmaOfRsi.Results.IsExactly(uninterrupted.SmaOfRsi.Results);

        // the next save holds the changed chain, so the next start matches it hub for hub
        Chain restarted = new(emaPeriods: 21);
        ObvHub restartedObv = restarted.Root.ToObvHub();
        ChainPersistence matched = await restarted.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposeMatched = matched.ConfigureAwait(true);
        matched.AddedHubs.Should().BeEmpty();
        matched.RemovedHubs.Should().BeEmpty();
        restarted.ShouldMatch(changed);
        restartedObv.Results.IsExactly(obv.Results);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PersistAsync_HubEqualToOneInsideAnother_KeepsBothExact(bool addsHub)
    {
        IReadOnlyList<Bar> bars = History;
        MemoryStore store = new();

        // Gator creates an Alligator of its own, so the chain holds one or two with the same identity
        BarHub first = new(150);
        AlligatorHub? own = addsHub ? null : first.ToAlligatorHub();
        GatorHub uninterrupted = first.ToGatorHub();
        first.Add(bars.Take(250).ToList());
        store.Records[Stream] = first.CaptureSnapshot();

        BarHub root = new(150);
        AlligatorHub? added = addsHub ? root.ToAlligatorHub() : null;
        GatorHub gator = root.ToGatorHub();
        ChainPersistence persistence = await root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);

        persistence.AddedHubs.Should().BeEmpty();
        persistence.RemovedHubs.Should().BeEmpty();
        root.Add(bars.Skip(250).ToList());
        first.Add(bars.Skip(250).ToList());

        gator.Results.IsExactly(uninterrupted.Results);
        added?.Results.IsExactly(bars.ToAlligator().TakeLast(150).ToList());
        own?.Results.Should().HaveCount(150);
    }

    [TestMethod]
    public async Task PersistAsync_ChangedChainWithoutNewItems_SavesItOnce()
    {
        MemoryStore store = new();
        Chain first = new(emaPeriods: 20);
        first.Root.Add(History.Take(100).ToList());
        store.Records[Stream] = first.Root.CaptureSnapshot();

        Chain changed = new(emaPeriods: 21);
        ChainPersistence persistence = await changed.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using (persistence.ConfigureAwait(true))
        {
            await persistence.FlushAsync(testContext.CancellationToken).ConfigureAwait(true);
        }

        store.Saves.Should().Be(1);

        Chain restarted = new(emaPeriods: 21);
        restarted.Root.RestoreSnapshot(store.Records[Stream]);
        restarted.ShouldMatch(changed);
    }

    [TestMethod]
    public async Task PersistAsync_EmptySnapshotOfOtherHubs_ReportsNothing()
    {
        MemoryStore store = new();
        store.Records[Stream] = new Chain(emaPeriods: 20).Root.CaptureSnapshot();

        ChainPersistence persistence = await new Chain(emaPeriods: 21).Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);

        persistence.Restored.Should().BeFalse();
        persistence.AddedHubs.Should().BeEmpty();
        persistence.RemovedHubs.Should().BeEmpty();
    }

    [TestMethod]
    [DynamicData(nameof(PrunedCorrection.Hubs), typeof(PrunedCorrection))]
    public async Task PersistAsync_AddedHub_MatchesOneSubscribedAfterTheRestore(string name, Func<IBarProvider<IBar>, IReadOnlyList<ISeries>> attach)
    {
        ArgumentNullException.ThrowIfNull(attach);

        IReadOnlyList<Bar> bars = Bars.Take(400).ToList();
        BarHub first = new(150);
        first.Add(bars.Take(350).ToList());
        byte[] snapshot = first.CaptureSnapshot();

        BarHub expectedRoot = new(150);
        expectedRoot.RestoreSnapshot(snapshot);
        IReadOnlyList<ISeries> expected = attach(expectedRoot);

        MemoryStore store = new();
        store.Records[Stream] = snapshot;
        BarHub root = new(150);
        IReadOnlyList<ISeries> added = attach(root);
        ChainPersistence persistence = await root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);

        persistence.Restored.Should().BeTrue();
        persistence.AddedHubs.Should().NotBeEmpty();
        added.Should().Equal(expected, name);

        Bar corrected = bars[300] with { Close = bars[300].Close * 1.01m };
        foreach (Bar bar in bars.Skip(350).Append(corrected))
        {
            root.Add(bar);
            expectedRoot.Add(bar);
        }

        added.Should().Equal(expected, name);
    }

    [TestMethod]
    public async Task PersistAsync_ChainAlreadyHoldsItems_Throws()
    {
        MemoryStore store = new();
        Chain chain = new();
        chain.Root.Add(History.Take(10).ToList());

        Func<Task> open = () => chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken);
        await open.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("*already holds items*").ConfigureAwait(true);

        store.Loads.Should().Be(0);
        chain.Root.Results.Should().HaveCount(10);

        // and the chain is free for persistence once it is rebuilt empty
        BarHub empty = new();
        ChainPersistence persistence = await empty.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PersistAsync_ItemAddedWhileLoading_ThrowsAndKeepsTheItem(bool hasRecord)
    {
        MemoryStore store = new();

        if (hasRecord)
        {
            Chain first = new();
            ChainPersistence saved = await first.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
            await using ConfiguredAsyncDisposable disposeSaved = saved.ConfigureAwait(true);
            first.Root.Add(History.Take(100).ToList());
        }

        byte[]? record = store.Records.GetValueOrDefault(Stream);
        Chain chain = new();
        ActsOnLoadStore busy = new(store, () => chain.Root.Add(History[100]));

        Func<Task> open = () => chain.Root.PersistAsync(busy, Stream, Options(), testContext.CancellationToken);
        await open.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("*already holds items*").ConfigureAwait(true);

        chain.Root.Results.Should().ContainSingle().Which.Timestamp.Should().Be(History[100].Timestamp);
        store.Records.GetValueOrDefault(Stream).Should().BeSameAs(record);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(0)]
    [DataRow(20)]
    [DataRow(21)]
    public async Task OpenAsync_ItemAddedAfterTheRestore_IsSavedAndLeavesTheResumePoint(int savedEmaPeriods)
    {
        MemoryStore store = new();

        if (savedEmaPeriods > 0)
        {
            Chain first = new(emaPeriods: savedEmaPeriods);
            ChainPersistence saved = await first.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
            await using ConfiguredAsyncDisposable disposeSaved = saved.ConfigureAwait(true);
            first.Root.Add(History.Take(100).ToList());
        }

        if (savedEmaPeriods < 0)
        {
            store.Records[Stream] = [.. "FQHS"u8, 99];
        }

        bool restores = savedEmaPeriods > 0;
        Chain chain = new();
        LateItemChain late = new(chain.Root, () => chain.Root.Add(History[120]));

        ChainPersistence persistence = await ChainPersistence.OpenAsync(late, store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        persistence.ResumeAfter.Should().Be(restores ? History[99].Timestamp : null);
        await persistence.DisposeAsync().ConfigureAwait(true);

        Chain restarted = new();
        ChainPersistence resumed = await restarted.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposeResumed = resumed.ConfigureAwait(true);
        resumed.ResumeAfter.Should().Be(History[120].Timestamp, "the late item counts as a change to save");
        restarted.ShouldMatch(chain);
    }

    [TestMethod]
    public async Task PersistAsync_OneAlreadyOpen_Throws()
    {
        MemoryStore store = new();
        Chain chain = new();

        ChainPersistence open = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);

        Func<Task> second = () => chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken);
        await second.Should().ThrowExactlyAsync<InvalidOperationException>().ConfigureAwait(true);

        await open.DisposeAsync().ConfigureAwait(true);
        ChainPersistence reopened = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposeReopened = reopened.ConfigureAwait(true);
    }

    [TestMethod]
    public async Task PersistAsync_StoreFailsToLoad_ThrowsAndLeavesTheChainFree()
    {
        MemoryStore store = new() { FailLoad = true };
        Chain chain = new();

        Func<Task> open = () => chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken);
        await open.Should().ThrowExactlyAsync<IOException>().ConfigureAwait(true);

        store.FailLoad = false;
        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);
        persistence.Restored.Should().BeFalse();
    }

    [TestMethod]
    public async Task PersistAsync_NotARootOrUnsupported_Throws()
    {
        MemoryStore store = new();

        BarHub root = new();
        EmaHub ema = root.ToEmaHub(20);
        Func<Task> subscribed = () => ema.PersistAsync(store, Stream, Options(), testContext.CancellationToken);
        await subscribed.Should().ThrowExactlyAsync<NotSupportedException>().ConfigureAwait(true);

        BarHub unsupported = new();
        _ = new NoSnapshotHub(unsupported, "CUSTOM");
        Func<Task> open = () => unsupported.PersistAsync(store, Stream, Options(), testContext.CancellationToken);
        await open.Should().ThrowExactlyAsync<NotSupportedException>().WithMessage("*CUSTOM*").ConfigureAwait(true);

        // the refused chain can open once the unsupported hub is gone
        unsupported.EndTransmission();
        ChainPersistence persistence = await unsupported.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);
    }

    [TestMethod]
    public async Task PersistAsync_BadArguments_Throws()
    {
        MemoryStore store = new();
        BarHub root = new();

        Func<Task> noStore = () => root.PersistAsync(null!, Stream, cancellationToken: testContext.CancellationToken);
        Func<Task> noStream = () => root.PersistAsync(store, " ", cancellationToken: testContext.CancellationToken);
        Func<Task> tooOften = () => root.PersistAsync(
            store, Stream, new ChainPersistenceOptions { Interval = TimeSpan.FromMilliseconds(999) }, testContext.CancellationToken);

        await noStore.Should().ThrowExactlyAsync<ArgumentNullException>().ConfigureAwait(true);
        await noStream.Should().ThrowExactlyAsync<ArgumentException>().ConfigureAwait(true);
        await tooOften.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>().ConfigureAwait(true);

        ChainPersistence persistence = await root.PersistAsync(store, Stream, cancellationToken: testContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposePersistence = persistence.ConfigureAwait(true);
    }

    [TestMethod]
    public async Task DisposeAsync_SaveFailedCallbackThrew_Throws()
    {
        FakeTimeProvider time = new();
        MemoryStore store = new() { FailSaves = 1 };
        Chain chain = new();

        ChainPersistenceOptions options = Options(time) with {
            SaveFailed = static _ => throw new InvalidOperationException("callback")
        };

        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, options, testContext.CancellationToken).ConfigureAwait(true);
        chain.Root.Add(History.Take(40).ToList());
        time.Advance(Interval);
        WaitUntil(() => persistence.LastSaveError is not null);

        Func<Task> dispose = async () => await persistence.DisposeAsync().ConfigureAwait(true);
        await dispose.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("callback").ConfigureAwait(true);

        store.Saves.Should().Be(1, "the last save still ran");
    }

    [TestMethod]
    public async Task PersistAsync_WithAFeed_SavesWhatTheFeedApplied()
    {
        IReadOnlyList<Bar> bars = History;
        MemoryStore store = new();
        Chain chain = new();

        ChainPersistence persistence = await chain.Root.PersistAsync(store, Stream, Options(), testContext.CancellationToken).ConfigureAwait(true);
        StreamFeed<IBar> feed = chain.Root.CreateFeed();

        foreach (Bar bar in bars.Take(120))
        {
            await feed.WriteAsync(bar, testContext.CancellationToken).ConfigureAwait(true);
        }

        // the feed drains into the chain first, then the last save holds every bar
        await feed.DisposeAsync().ConfigureAwait(true);
        await persistence.DisposeAsync().ConfigureAwait(true);

        Chain restored = new();
        restored.Root.RestoreSnapshot(store.Records.Values.Single());
        restored.Root.Results[^1].Timestamp.Should().Be(bars[119].Timestamp);
    }

    private static ChainPersistenceOptions Options(TimeProvider? time = null)
        => new() { Interval = Interval, TimeProvider = time ?? new FakeTimeProvider() };

    // a fake clock fires the saver on another thread, so wait for its effect
    private static void WaitUntil(Func<bool> condition)
        => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10)).Should().BeTrue();

    private static bool Advanced(FakeTimeProvider time, Func<bool> condition)
    {
        if (condition())
        {
            return true;
        }

        time.Advance(Interval);
        Thread.Sleep(5);
        return condition();
    }

    /// <summary>
    /// A store in memory that counts calls and fails on request.
    /// </summary>
    internal sealed class MemoryStore : ISnapshotStore
    {
        private int _saves;
        private int _loads;

        public ConcurrentDictionary<string, byte[]> Records { get; } = new();

        public int Saves => Volatile.Read(ref _saves);

        public int Loads => Volatile.Read(ref _loads);

        public int FailSaves { get; set; }

        public bool FailLoad { get; set; }

        public MemoryStore Copy()
        {
            MemoryStore copy = new();
            foreach (KeyValuePair<string, byte[]> record in Records)
            {
                copy.Records[record.Key] = record.Value;
            }

            return copy;
        }

        public ValueTask<byte[]?> LoadAsync(string stream, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _loads);
            return FailLoad
                ? throw new IOException("load failed")
                : ValueTask.FromResult(Records.GetValueOrDefault(stream));
        }

        public ValueTask SaveAsync(string stream, ReadOnlyMemory<byte> snapshot, CancellationToken cancellationToken)
        {
            if (FailSaves > 0)
            {
                FailSaves--;
                throw new IOException("save failed");
            }

            Records[stream] = snapshot.ToArray();
            Interlocked.Increment(ref _saves);
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>
    /// A chain that gets an item right after opening last checks or restores it.
    /// </summary>
    private sealed class LateItemChain(IPersistableChain inner, Action addItem) : IPersistableChain
    {
        private int _checks;

        public long ChainRevision => inner.ChainRevision;

        public byte[] CaptureSnapshot() => inner.CaptureSnapshot();

        public RestoredChain RestoreSnapshot(ReadOnlySpan<byte> snapshot)
        {
            try
            {
                return inner.RestoreSnapshot(snapshot);
            }
            finally
            {
                addItem();
            }
        }

        public void ThrowIfNotPersistable() => inner.ThrowIfNotPersistable();

        public void ThrowIfHoldsItems()
        {
            inner.ThrowIfHoldsItems();

            // the second check follows the load, when the store holds nothing
            if (++_checks == 2)
            {
                addItem();
            }
        }

        public void ReleasePersistence() => inner.ReleasePersistence();
    }

    /// <summary>
    /// A store whose load runs an action first, as a feed that started too early would.
    /// </summary>
    private sealed class ActsOnLoadStore(MemoryStore inner, Action onLoad) : ISnapshotStore
    {
        public ValueTask<byte[]?> LoadAsync(string stream, CancellationToken cancellationToken)
        {
            onLoad();
            return inner.LoadAsync(stream, cancellationToken);
        }

        public ValueTask SaveAsync(string stream, ReadOnlyMemory<byte> snapshot, CancellationToken cancellationToken)
            => inner.SaveAsync(stream, snapshot, cancellationToken);
    }
}
