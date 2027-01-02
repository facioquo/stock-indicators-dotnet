using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class StateSnapshot : TestBase
{
    private const int Lookback = 14;
    private const int Split = 120;
    private const string RsiLineage = "BARS/RSI(14)";

    private static (BarHub Bars, RsiHub Rsi) Chain(IEnumerable<Bar> bars, int lookback = Lookback, int? maxCacheSize = null)
    {
        BarHub barHub = new(maxCacheSize);
        RsiHub rsi = barHub.ToRsiHub(lookback);
        barHub.Add(bars.ToList());
        return (barHub, rsi);
    }

    /// <summary>
    /// Builds a chain restored from a snapshot of the first <paramref name="split"/> bars.
    /// </summary>
    private static (BarHub Bars, RsiHub Rsi, RsiHub Source) StartFromSnapshot(
        IReadOnlyList<Bar> bars, int split = Split, int? maxCacheSize = null)
    {
        (BarHub source, RsiHub sourceRsi) = Chain(bars.Take(split), maxCacheSize: maxCacheSize);

        BarHub barHub = new(maxCacheSize);
        RsiHub rsi = barHub.ToRsiHub(Lookback);
        barHub.RestoreSnapshot(source.CaptureSnapshot());

        return (barHub, rsi, sourceRsi);
    }

    private static Bar Revise(Bar bar, decimal by = 1m)
        => new(bar.Timestamp, bar.Open, bar.High + by, bar.Low, bar.Close + (by / 2), bar.Volume);

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    [TestMethod]
    public void Restore_ResumesBitExact()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();

        (BarHub barHub, RsiHub rsi, RsiHub source) = StartFromSnapshot(bars);

        rsi.Cache.Should().HaveCount(Split);
        rsi.Cache.Should().Equal(source.Cache);

        barHub.Add(bars.Skip(Split).ToList());

        rsi.Results.IsExactly(bars.ToRsi(Lookback));
    }

    [TestMethod]
    public void Capture_HoldsBarsAndOneRecordPerHub_NoResults()
    {
        // the bars and each hub's prune boundary are enough to rebuild every result
        BarHub barHub = new();
        RsiHub rsi = barHub.ToRsiHub(Lookback);
        EmaHub ema = rsi.ToEmaHub(20);
        AdxHub adx = barHub.ToAdxHub(Lookback);
        barHub.Add(Bars.Take(60).ToList());

        ChainSnapshot snapshot = barHub.CaptureSnapshot().Open();

        snapshot.RootLineage.Should().Be("BARS");
        snapshot.ResultShape.Should().Be(SnapshotJson<Bar>.Shape);
        snapshot.Records.Select(static r => r.Lineage)
            .Should().BeEquivalentTo([rsi.SnapshotLineage, adx.SnapshotLineage, ema.SnapshotLineage]);
        ema.SnapshotLineage.Should().Be("BARS/RSI(14)/EMA(20)");

        // an unpruned hub keeps nothing from before its cache
        snapshot.RecordFor(RsiLineage).Should().BeEquivalentTo(new NodeRecord(2, 0, false, 0, [], [], [], new byte[24]),
            static o => o.Excluding(static r => r.State));
    }

    [TestMethod]
    public void Capture_ThenMoreBars_SnapshotStillHoldsTheEarlierCache()
    {
        (BarHub barHub, _) = Chain(Bars.Take(60));
        byte[] snapshot = barHub.CaptureSnapshot();

        barHub.Add(Bars.Skip(60).Take(20).ToList());

        (BarHub target, RsiHub rsi) = Chain([]);
        target.RestoreSnapshot(snapshot);

        target.Cache.Should().HaveCount(60);
        rsi.Cache.Should().HaveCount(60);
    }

    [TestMethod]
    public void Capture_FromASubscribedHub_Throws()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));

        rsi.SupportsSnapshots.Should().BeFalse();

        Action capture = () => rsi.CaptureSnapshot();
        Action restore = () => rsi.RestoreSnapshot([0]);

        capture.Should().ThrowExactly<NotSupportedException>().WithMessage("*RSI(14)*root*");
        restore.Should().ThrowExactly<NotSupportedException>().WithMessage("*RSI(14)*root*");
    }

    [TestMethod]
    public void Capture_UnsupportedHubs_ThrowsNamingEachOne()
    {
        // a chain that could not be restored is never written
        BarHub barHub = new();
        barHub.ToRsiHub(Lookback);
        _ = new NoSnapshotHub(barHub, "FIRST");
        new NoSnapshotHub(barHub, "SECOND").ToEmaHub(5);
        barHub.Add(Bars.Take(60).ToList());

        barHub.SupportsSnapshots.Should().BeFalse();

        Action capture = () => barHub.CaptureSnapshot();

        capture.Should().ThrowExactly<NotSupportedException>()
            .WithMessage("*FIRST (no snapshot support yet); SECOND (no snapshot support yet), and any hubs chained after them*")
            .Which.Message.Should().NotContain("EMA(5)", "a hub after an unsupported one is covered by naming that one");
    }

    [TestMethod]
    public void Capture_TwoSeriesHub_ThrowsFromEitherRoot()
    {
        // a snapshot of one chain cannot restore a hub that also reads another
        BarHub first = new();
        BarHub second = new();
        first.ToCorrelationHub(second, 20);
        first.Add(Bars.Take(60).ToList());
        second.Add(Bars.Take(60).ToList());

        foreach (BarHub root in new[] { first, second })
        {
            root.SupportsSnapshots.Should().BeFalse();

            Action capture = () => root.CaptureSnapshot();
            capture.Should().ThrowExactly<NotSupportedException>().WithMessage("*two-series hub that also reads another chain*");
        }
    }

    [TestMethod]
    public void Restore_TwoSeriesHubWithAnotherOtherInput_Throws()
    {
        // the other input is part of a two-series hub's identity
        BarHub source = new();
        source.ToCorrelationHub(source.ToEmaHub(5), 20);
        source.Add(Bars.Take(60).ToList());

        BarHub other = new();
        other.ToCorrelationHub(other.ToEmaHub(6), 20);

        Action restore = () => other.RestoreSnapshot(source.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>()
            .WithMessage("*no record for*PAIR(BARS/EMA(6))*no hub for*PAIR(BARS/EMA(5))*");
        other.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Capture_ObserverThatIsNotAHub_IsLeftOut()
    {
        // an app's own observer holds no chain state
        BarHub barHub = new();
        barHub.ToRsiHub(Lookback);
        using IDisposable subscription = barHub.Subscribe(new CountingObserver());
        barHub.Add(Bars.Take(60).ToList());

        barHub.SupportsSnapshots.Should().BeTrue();
        barHub.CaptureSnapshot().Open().Records.Should().ContainSingle();
    }

    [TestMethod]
    public void Restore_OtherHubSettings_ThrowsAndLeavesTheChainUntouched()
    {
        (BarHub source, _) = Chain(Bars.Take(60), 14);
        byte[] snapshot = source.CaptureSnapshot();

        (BarHub other, RsiHub rsi) = Chain(Bars.Skip(10).Take(60), 10);
        IBar[] barsBefore = [.. other.Cache];
        RsiResult[] before = [.. rsi.Cache];

        Action restore = () => other.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>()
            .WithMessage("*no record for BARS/RSI(10); no hub for BARS/RSI(14)*");
        other.Cache.Should().Equal(barsBefore);
        rsi.Cache.Should().Equal(before);
    }

    [TestMethod]
    public void Restore_SameHubChainedAfterOtherHubs_Throws()
    {
        // EMA(20) of the closes and EMA(20) of RSI(14) line up bar for bar, so only the lineage tells them apart
        BarHub sourceBars = new();
        sourceBars.ToEmaHub(20);
        sourceBars.Add(Bars.Take(60).ToList());

        BarHub targetBars = new();
        targetBars.ToRsiHub(Lookback).ToEmaHub(20);

        Action restore = () => targetBars.RestoreSnapshot(sourceBars.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>()
            .WithMessage("*no record for BARS/RSI(14), BARS/RSI(14)/EMA(20); no hub for BARS/EMA(20)*");
        targetBars.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_HubAddedSinceCapture_Throws_ThenSubscribingAfterRestoreWorks()
    {
        // a hub with no record would silently start over, so the restore refuses it
        IReadOnlyList<Bar> bars = Bars.Take(100).ToList();
        (BarHub source, _) = Chain(bars.Take(60));
        byte[] snapshot = source.CaptureSnapshot();

        (BarHub barHub, _) = Chain([]);
        SmaHub added = barHub.ToSmaHub(10);

        Action restore = () => barHub.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>()
            .WithMessage("*no record for BARS/SMA(10)*subscribe new hubs afterward*");
        added.Unsubscribe();

        // restored first, then subscribed: an explicit step, and the new hub fills from the restored bars
        barHub.RestoreSnapshot(snapshot);
        SmaHub sma = barHub.ToSmaHub(10);
        barHub.Add(bars.Skip(60).ToList());

        sma.Results.IsExactly(bars.ToSma(10));
    }

    [TestMethod]
    public void Restore_HubRemovedSinceCapture_Throws()
    {
        // a record with no hub means part of the saved chain would be dropped
        BarHub source = new();
        source.ToRsiHub(Lookback);
        source.ToSmaHub(10);
        source.Add(Bars.Take(60).ToList());

        (BarHub target, RsiHub rsi) = Chain([]);

        Action restore = () => target.RestoreSnapshot(source.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*no hub for BARS/SMA(10)*");
        target.Cache.Should().BeEmpty();
        rsi.Cache.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Restore_OtherCountOfIdenticalHubs_Throws(bool extraRecord)
    {
        BarHub source = new();
        source.ToSmaHub(10);
        BarHub target = new();
        target.ToSmaHub(10);
        (extraRecord ? source : target).ToSmaHub(10);
        source.Add(Bars.Take(60).ToList());

        Action restore = () => target.RestoreSnapshot(source.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>()
            .WithMessage(extraRecord ? "*no hub for BARS/SMA(10)*" : "*no record for BARS/SMA(10)*");
        target.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_TwoIdenticalHubs_EachTakesARecord()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();
        BarHub source = new(150);
        source.ToRsiHub(Lookback);
        source.ToRsiHub(Lookback);
        source.Add(bars.Take(Split).ToList());

        BarHub barHub = new(150);
        RsiHub first = barHub.ToRsiHub(Lookback);
        RsiHub second = barHub.ToRsiHub(Lookback);
        barHub.RestoreSnapshot(source.CaptureSnapshot());
        barHub.Add(bars.Skip(Split).ToList());

        IReadOnlyList<RsiResult> expected = bars.ToRsi(Lookback).TakeLast(150).ToList();
        first.Results.IsExactly(expected);
        second.Results.IsExactly(expected);
    }

    [TestMethod]
    public void Capture_UnderAnyCulture_RestoresUnderAnother()
    {
        // the display name formats the multiplier with the current culture; the identity does not
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();
        CultureInfo original = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            BarHub sourceBars = new();
            SuperTrendHub source = sourceBars.ToSuperTrendHub(10, 3.5);
            sourceBars.Add(bars.Take(Split).ToList());

            source.Name.Should().Be("SUPERTREND(10,3,5)");
            byte[] snapshot = sourceBars.CaptureSnapshot();

            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            BarHub barHub = new();
            SuperTrendHub hub = barHub.ToSuperTrendHub(10, 3.5);
            barHub.RestoreSnapshot(snapshot);
            barHub.Add(bars.Skip(Split).ToList());

            snapshot.Open().Records.Single().Lineage.Should().Be("BARS/SUPERTREND(10,3.5)");
            hub.Results.IsExactly(bars.ToSuperTrend(10, 3.5));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [TestMethod]
    public void Restore_OtherFormatVersion_Throws()
    {
        (BarHub barHub, _) = Chain(Bars.Take(60));
        byte[] snapshot = (barHub.CaptureSnapshot().Open() with { FormatVersion = 99 }).Write();

        Action restore = () => barHub.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*format 99*");
    }

    [TestMethod]
    public void Restore_OtherRootOrItemShape_Throws()
    {
        (BarHub barHub, _) = Chain(Bars.Take(60));
        ChainSnapshot snapshot = barHub.CaptureSnapshot().Open();

        Action otherRoot = () => barHub.RestoreSnapshot((snapshot with { RootLineage = "QUOTES" }).Write());
        Action otherShape = () => barHub.RestoreSnapshot((snapshot with { ResultShape = "Bar{Timestamp:DateTime}" }).Write());

        otherRoot.Should().ThrowExactly<InvalidDataException>().WithMessage("*for QUOTES, not BARS*");
        otherShape.Should().ThrowExactly<InvalidDataException>().WithMessage("*shape*");
    }

    [TestMethod]
    public void Restore_MalformedEnvelope_Throws()
    {
        (BarHub barHub, RsiHub rsi) = Chain(Bars.Take(60));
        byte[] snapshot = barHub.CaptureSnapshot();
        ChainSnapshot open = snapshot.Open();
        RsiResult[] before = [.. rsi.Cache];

        // the body is every byte before the checksum; a changed body is sealed again,
        // so the structural checks are reached rather than the checksum
        byte[] body = snapshot[..^SHA256.HashSizeInBytes];

        byte[] otherMagic = [.. snapshot];
        otherMagic[0] = (byte)'X';

        // the length prefix of the root lineage claims more bytes than follow
        byte[] longBlock = [.. body];
        BitConverter.GetBytes(int.MaxValue).CopyTo(longBlock, 5);

        // the pruned flag follows the magic, the version and the two strings
        int flagOffset = 5 + 4 + Encoding.UTF8.GetByteCount(open.RootLineage) + 4 + Encoding.UTF8.GetByteCount(open.ResultShape);
        body[flagOffset].Should().Be(0);
        byte[] badFlag = [.. body];
        badFlag[flagOffset] = 2;

        // the record count follows the flag and the items block
        int countOffset = flagOffset + 1 + 4 + open.Items.Length;
        BitConverter.ToInt32(body, countOffset).Should().Be(1);
        byte[] negativeCount = [.. body];
        BitConverter.GetBytes(-1).CopyTo(negativeCount, countOffset);
        byte[] extraCount = [.. body];
        BitConverter.GetBytes(2).CopyTo(extraCount, countOffset);

        (string Case, byte[] Bytes, string Message)[] cases = [
            ("empty", [], "*not a stream hub snapshot*"),
            ("other magic", otherMagic, "*not a stream hub snapshot*"),
            ("shorter than a checksum", snapshot[..8], "*shorter*"),
            ("truncated", snapshot[..^1], "*checksum*"),
            ("trailing byte", [.. snapshot, 0], "*checksum*"),
            ("truncated body", ChainSnapshot.Seal(body.AsSpan(..^1)), "*shorter*"),
            ("trailing body byte", ChainSnapshot.Seal([.. body, 0]), "*longer*"),
            ("oversized block", ChainSnapshot.Seal(longBlock), "*shorter*"),
            ("pruned flag", ChainSnapshot.Seal(badFlag), "*flag*"),
            ("negative record count", ChainSnapshot.Seal(negativeCount), "*negative*"),
            ("record count past the end", ChainSnapshot.Seal(extraCount), "*shorter*"),
        ];

        foreach ((string label, byte[] bytes, string message) in cases)
        {
            Action restore = () => barHub.RestoreSnapshot(bytes);
            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
            rsi.Cache.Should().Equal(before, label);
        }

        barHub.Add(Bars.Skip(60).Take(20).ToList());
        rsi.Results.IsExactly(Bars.Take(80).ToList().ToRsi(Lookback));
    }

    [TestMethod]
    public void Restore_ChangedBarValueOrRecordByte_ThrowsChecksumMismatch()
    {
        // a changed value keeps every structural check passing, so only the checksum can refuse it
        (BarHub barHub, RsiHub rsi) = Chain(Bars.Take(200), maxCacheSize: 150);
        byte[] snapshot = barHub.CaptureSnapshot();
        ChainSnapshot open = snapshot.Open();
        RsiResult[] before = [.. rsi.Cache];

        // the lowest bit of the newest bar's volume, whose four parts are the items' last 16 bytes
        int itemsAt = snapshot.AsSpan().IndexOf(open.Items);
        byte[] changedBar = [.. snapshot];
        changedBar[itemsAt + open.Items.Length - 16] ^= 0x01;

        // a middle byte of the boundary average gain, in the last 24 bytes of the RSI record
        byte[] record = open.Records.Single().Bytes;
        int stateAt = snapshot.AsSpan().LastIndexOf(record) + record.Length - 24;
        byte[] changedRecord = [.. snapshot];
        changedRecord[stateAt + 3] ^= 0x01;

        foreach ((string label, byte[] bytes) in new[] { ("bar value", changedBar), ("record", changedRecord) })
        {
            Action restore = () => barHub.RestoreSnapshot(bytes);
            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage("*checksum*", label);
            rsi.Cache.Should().Equal(before, label);
        }
    }

    [TestMethod]
    public void ResultShape_EnumMember_ListsEachEnumeratorAndItsValue()
    {
        // an enum stored as its number changes meaning when an enumerator is inserted or renumbered,
        // so the shape lists them and such a change reads as another shape
        string shape = SnapshotJson<PivotsResult>.Shape;

        shape.Should().Contain("HighTrend:PivotTrend[Hh=0,Lh=1,Hl=2,Ll=3]?");
        shape.Should().Contain("LowTrend:PivotTrend[Hh=0,Lh=1,Hl=2,Ll=3]?");
    }

    [TestMethod]
    public void SnapshotJson_ItemsWithMissingOtherOrRepeatedMembers_Throws()
    {
        // an item is stored as its timestamp ticks (with the kind in the top bits) and its members
        long ticks = SnapshotCodec.ToStored(Bars[0].Timestamp);
        Encoding.UTF8.GetString(SnapshotJson<RsiResult>.Write([new RsiResult(Bars[0].Timestamp, null)]))
            .Should().Be($"[{{\"Timestamp\":{ticks},\"Rsi\":null}}]");

        (string Case, byte[] Json, string Message)[] cases = [
            ("missing member", Utf8($"[{{\"Timestamp\":{ticks}}}]"), "*missing a member*"),
            ("renamed member", Utf8($"[{{\"Timestamp\":{ticks},\"RsiValue\":null}}]"), "*unknown member 'RsiValue'*"),
            ("extra member", Utf8($"[{{\"Timestamp\":{ticks},\"Rsi\":null,\"Extra\":1}}]"), "*unknown member 'Extra'*"),
            ("repeated member", Utf8($"[{{\"Timestamp\":{ticks},\"Rsi\":null,\"Rsi\":50}}]"), "*repeats the member 'Rsi'*"),
            ("lone surrogate in a name", Utf8("[{\"\\uD800\":1,\"Rsi\":null}]"), "*member name that is not valid text*"),
            ("invalid UTF-8 in a name", [.. "[{\""u8, 0xFF, 0xFE, .. "\":1}]"u8], "*member name that is not valid text*"),
            ("null result", Utf8("[null]"), "*not a JSON object*"),
            ("null results", Utf8("null"), "*not a JSON array*"),
            ("object for array", Utf8("{}"), "*not a JSON array*"),
            ("truncated", Utf8($"[{{\"Timestamp\":{ticks},\"Rsi\":null}}"), "*cannot be read*"),
            ("text timestamp", Utf8("[{\"Timestamp\":\"2017-01-03\",\"Rsi\":null}]"), "*cannot be read*"),
            ("timestamp kind out of range", Utf8($"[{{\"Timestamp\":{ticks | (3L << 62)},\"Rsi\":null}}]"), "*cannot be read*"),
            ("text value", Utf8($"[{{\"Timestamp\":{ticks},\"Rsi\":\"x\"}}]"), "*cannot be read*"),
        ];

        foreach ((string label, byte[] json, string message) in cases)
        {
            Action read = () => SnapshotJson<RsiResult>.Read(json);
            read.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
        }
    }

    [TestMethod]
    public void Restore_RootItemsOutOfOrder_Throws()
    {
        List<Bar> bars = [.. Bars.Take(60)];
        BarHub source = new();
        source.Add(bars);
        ChainSnapshot snapshot = source.CaptureSnapshot().Open();

        Bar[] reversed = [.. Enumerable.Reverse(bars)];
        Bar[] repeated = [.. bars.Take(30), bars[29], .. bars.Skip(31)];

        foreach ((string label, Bar[] items) in new[] { ("reversed", reversed), ("repeated", repeated) })
        {
            BarHub target = new();
            byte[] bad = (snapshot with { Items = SnapshotItems.WriteBars([.. items]) }).Write();

            Action restore = () => target.RestoreSnapshot(bad);
            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage("*ascending*", label);
            target.Cache.Should().BeEmpty(label);
        }
    }

    [TestMethod]
    public void Restore_MoreItemsThanCacheHolds_Throws()
    {
        BarHub source = new();
        source.Add(Bars.Take(100).ToList());

        BarHub small = new(maxCacheSize: 50);

        Action restore = () => small.RestoreSnapshot(source.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*cache limit*");
        small.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_IntoUsedChain_DropsItsOldLastItem()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();

        // the target has already computed the very next bar, so its last item
        // equals the result the restored hub is about to produce
        (BarHub barHub, RsiHub rsi) = Chain(bars.Take(Split + 1));

        (BarHub source, _) = Chain(bars.Take(Split));
        barHub.RestoreSnapshot(source.CaptureSnapshot());

        barHub.Add(bars[Split]);

        rsi.Results.Should().HaveCount(Split + 1, "the next bar must not be suppressed as a repeat");
        rsi.Results.IsExactly(bars.Take(Split + 1).ToList().ToRsi(Lookback));
    }

    [TestMethod]
    public void Restore_PrunedHistory_StillRefusesOlderBars()
    {
        List<Bar> bars = [.. Bars.Take(260)];
        BarHub source = new(150);
        source.Add(bars);

        BarHub target = new(150);
        target.RestoreSnapshot(source.CaptureSnapshot());

        List<BarRejectionReason> reasons = [];
        target.BarRejected += (_, e) => reasons.Add(e.Reason);

        // older than the restored head, and inside the pruned span
        target.Add(bars[10]);

        reasons.Should().Equal(BarRejectionReason.PrunedHistory);
    }

    [TestMethod]
    public void Restore_NeverPrunedSnapshot_DoesNotReopenAPrunedSpan()
    {
        List<Bar> bars = [.. Bars.Take(260)];
        BarHub pruned = new(150);
        pruned.Add(bars);

        BarHub fresh = new(150);
        fresh.Add(bars.Skip(200).Take(20).ToList());
        byte[] neverPruned = fresh.CaptureSnapshot();
        neverPruned.Open().PrunedThrough.Should().BeNull();

        pruned.RestoreSnapshot(neverPruned);

        List<BarRejectionReason> reasons = [];
        pruned.BarRejected += (_, e) => reasons.Add(e.Reason);
        pruned.Add(bars[10]);

        reasons.Should().Equal(BarRejectionReason.PrunedHistory);
    }

    [TestMethod]
    public void Capture_BarHubEmptiedThenGivenOlderBars_ThrowsUntilNewerBarsReplaceThem()
        => AssertRefusedWhileOlder<BarHub, IBar>(static () => new(5), static i => new Bar(Bars[i].Timestamp, 1m, 1m, 1m, 1m, 1m));

    [TestMethod]
    public void Capture_TradeTickHubEmptiedThenGivenOlderTrades_ThrowsUntilNewerTradesReplaceThem()
        => AssertRefusedWhileOlder<TradeTickHub, ITradeTick>(static () => new(5), static i => new TradeTick(Bars[i].Timestamp, 1m, 1m, $"{i}"));

    [TestMethod]
    public void Capture_OlderSnapshotRestoredIntoAHubPrunedFurther_Throws()
    {
        BarHub hub = new(150);
        hub.Add(Bars.Take(200).ToList());
        byte[] older = hub.CaptureSnapshot();
        hub.Add(Bars.Skip(200).Take(50).ToList());

        hub.RestoreSnapshot(older);

        FluentActions.Invoking(hub.CaptureSnapshot).Should().ThrowExactly<InvalidOperationException>()
            .WithMessage("*older snapshot was restored*");
    }

    private static void AssertRefusedWhileOlder<THub, TItem>(Func<THub> create, Func<int, TItem> item)
        where THub : StreamHub<TItem, TItem>
        where TItem : ISeries
    {
        THub source = create();

        // prunes items 0 to 2
        source.Add(Enumerable.Range(0, 8).Select(item));
        source.RemoveRange(0, notify: true);

        // the cache holds an item from the pruned history until item 7 arrives
        for (int i = 0; i < 7; i++)
        {
            source.Add(item(i));
            FluentActions.Invoking(source.CaptureSnapshot).Should().ThrowExactly<InvalidOperationException>()
                .WithMessage("*holds items from its pruned history out of order*");
        }

        source.Results.Should().HaveCount(5, "a refused capture changes nothing");
        source.Add(item(7));

        THub target = create();
        target.RestoreSnapshot(source.CaptureSnapshot());
        target.Results.Should().Equal(source.Results);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void Restore_MoreTicksAtOneTimestampThanTheCacheHolds_Restores(int later)
    {
        DateTime time = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        TradeTickHub source = new(maxCacheSize: 50);
        source.Add(new TradeTick(time, 100m, 1m));

        for (int i = 0; i < 80; i++)
        {
            source.Add(new TradeTick(time.AddSeconds(1), 100m + i, 1m, $"{i}"));
        }

        for (int i = 0; i < later; i++)
        {
            source.Add(new TradeTick(time.AddSeconds(2 + i), 100m, 1m));
        }

        // the ticks at one timestamp stay until the second newer one
        source.Cache.Count.Should().Be(later == 2 ? 2 : 80 + later);

        TradeTickHub target = new(maxCacheSize: 50);
        target.RestoreSnapshot(source.CaptureSnapshot());
        target.Results.Should().Equal(source.Results);
    }

    [TestMethod]
    public void Restore_MoreTicksThanAPruneKeeps_Throws()
    {
        DateTime time = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        // spread over timestamps, as many ticks could not have outlived a prune
        TradeTickHub roomy = new(maxCacheSize: 100);

        for (int i = 0; i < 80; i++)
        {
            roomy.Add(new TradeTick(time.AddSeconds(i), 100m + i, 1m));
        }

        Action restore = () => new TradeTickHub(maxCacheSize: 50).RestoreSnapshot(roomy.CaptureSnapshot());
        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("Snapshot holds more items than the cache limit of 50.");
    }

    [TestMethod]
    public void Restore_OversizedItems_FailsBeforeBuildingAnyItem()
    {
        BarHub source = new();
        source.Add(Bars.Take(51).ToList());
        ChainSnapshot open = source.CaptureSnapshot().Open();

        // the count alone, with no bars after it: building any bar would fail otherwise
        byte[] items = open.Items[..sizeof(int)];

        BarHub small = new(maxCacheSize: 50);
        Action restore = () => small.RestoreSnapshot((open with { Items = items }).Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("Snapshot holds more items than the cache limit of 50.");
        small.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_PrunedBoundaryInsideItsItems_Throws()
    {
        (BarHub barHub, RsiHub rsi) = Chain(Bars.Take(60));
        RsiResult[] before = [.. rsi.Cache];
        ChainSnapshot open = Chain(Bars.Take(60)).Bars.CaptureSnapshot().Open();

        foreach (DateTime inside in new[] { Bars[0].Timestamp, Bars[30].Timestamp })
        {
            Action restore = () => barHub.RestoreSnapshot((open with { PrunedThrough = inside }).Write());

            restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*pruned boundary does not precede its items*");
            rsi.Cache.Should().Equal(before);
        }
    }

    [TestMethod]
    public void Restore_RecordsPrunedPastTheRootHead_Throws()
    {
        (BarHub earlier, _) = Chain(Bars.Take(200), maxCacheSize: 150);
        (BarHub later, _) = Chain(Bars.Take(250), maxCacheSize: 150);
        ChainSnapshot mixed = earlier.CaptureSnapshot().Open() with { Records = later.CaptureSnapshot().Open().Records };

        BarHub target = new(150);
        _ = target.ToRsiHub(Lookback);
        Action restore = () => target.RestoreSnapshot(mixed.Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*history that does not precede the restored items*");
        target.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_LeadingResultsInsideTheProvidersOwn_Throws()
    {
        BarHub source = new(150);
        RenkoHub inner = source.ToRenkoHub(2.5m);
        RenkoHub outer = inner.ToRenkoHub(3m);
        source.Add(Bars.Take(400).ToList());
        ChainSnapshot open = source.CaptureSnapshot().Open();

        // the inner hub's bricks from before the oldest bar, given to the hub that rebuilds from them
        byte[] innerRecord = open.Records.Single(r => r.Lineage == inner.SnapshotLineage).Bytes;
        ChainSnapshot mixed = open with {
            Records = [.. open.Records.Select(r => r.Lineage == outer.SnapshotLineage ? r with { Bytes = innerRecord } : r)]
        };

        BarHub target = new(150);
        _ = target.ToRenkoHub(2.5m).ToRenkoHub(3m);
        Action restore = () => target.RestoreSnapshot(mixed.Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*history that does not precede the restored items*");
    }

    [TestMethod]
    public void Restore_HubThatPrunedItsOwnCachePastTheRootHead_Restores()
    {
        // Renko keeps its bricks when the bars prune, so a busy Renko prunes its own cache
        // at bricks newer than the oldest cached bar
        Random random = new(7);
        decimal price = 100m;
        List<Bar> bars = [.. Enumerable.Range(0, 300).Select(i => {
            price += (decimal)(random.NextDouble() - 0.5) * 4m;
            return new Bar(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(i), price, price + 1m, price - 1m, price, 1000m);
        })];

        BarHub source = new(maxCacheSize: 100);
        RenkoHub sourceRenko = source.ToRenkoHub(0.5m);
        source.Add(bars.Take(250).ToList());
        NodeRecord record = source.CaptureSnapshot().Open().RecordFor(sourceRenko.SnapshotLineage);
        record.HasPrunedThrough.Should().BeTrue();
        SnapshotCodec.FromStored(record.PrunedThrough).Should()
            .BeAfter(source.Cache[0].Timestamp, "the setup must prune bricks past the root head");

        BarHub target = new(maxCacheSize: 100);
        RenkoHub renko = target.ToRenkoHub(0.5m);
        target.RestoreSnapshot(source.CaptureSnapshot());

        renko.Cache.Should().Equal(sourceRenko.Cache);

        source.Add(bars.Skip(250).ToList());
        target.Add(bars.Skip(250).ToList());
        renko.Cache.Should().Equal(sourceRenko.Cache);
    }

    [TestMethod]
    public void SnapshotJson_EnumValueItsTypeDoesNotDefine_Throws()
    {
        PivotsResult[] results = [
            new(Bars[0].Timestamp, 1m, null, 1m, null, PivotTrend.Hh, null),
            new(Bars[1].Timestamp, null, 2m, null, 2m, null, PivotTrend.Ll)
        ];
        string json = Encoding.UTF8.GetString(SnapshotJson<PivotsResult>.Write(results));

        SnapshotJson<PivotsResult>.Read(Utf8(json)).Should().Equal(results);

        Action read = () => SnapshotJson<PivotsResult>.Read(Utf8(json.Replace("\"HighTrend\":0", "\"HighTrend\":99", StringComparison.Ordinal)));

        read.Should().ThrowExactly<InvalidDataException>().WithMessage("*HighTrend holds 99, which its enum type does not define*");
    }

    [TestMethod]
    public void Restore_Rejected_KeepsAFault()
    {
        BarHub target = new();
        RsiHub rsi = target.ToRsiHub(Lookback);
        target.Add(Bars.Take(30).ToList());
        RsiResult[] before = [.. rsi.Cache];

        Bar bar = Bars[29];
        for (int i = 0; i < 150 && !target.IsFaulted; i++)
        {
            try
            {
                target.Add(bar);
            }
            catch (OverflowException)
            {
                break;
            }
        }

        target.IsFaulted.Should().BeTrue("the setup must fault the hub");

        (BarHub source, _) = Chain(Bars.Take(60), lookback: 10);
        Action restore = () => target.RestoreSnapshot(source.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>();
        target.IsFaulted.Should().BeTrue();
        rsi.Cache.Should().Equal(before);
    }

    [TestMethod]
    public void Restore_ThenBarsOfAnotherSeries_TakesThemAsTheSameStream()
    {
        // a snapshot names its hubs, not the instrument, interval, or source of its bars,
        // so the library cannot tell another series from the one it was captured on
        IReadOnlyList<Bar> bars = Bars.Take(Split).ToList();
        DateTime next = bars[^1].Timestamp;
        List<Bar> other = [.. Bars.Skip(300).Take(40).Select((b, i) => new Bar(
            next.AddHours(i + 1), b.Open * 3m, b.High * 3m, b.Low * 3m, b.Close * 3m, b.Volume / 10))];

        (BarHub barHub, RsiHub rsi, _) = StartFromSnapshot(bars);

        List<BarRejectionReason> reasons = [];
        barHub.BarRejected += (_, e) => reasons.Add(e.Reason);

        barHub.Add(other);

        // a bar at a restored timestamp is a correction, whichever series it came from
        Bar replaced = new(bars[^5].Timestamp, 1m, 1m, 1m, 1m, 1m);
        barHub.Add(replaced);

        reasons.Should().BeEmpty();

        List<Bar> stream = [.. bars, .. other];
        stream[Split - 5] = replaced;
        rsi.Results.IsExactly(stream.ToRsi(Lookback));
    }

    [TestMethod]
    public void Restore_ClearsAStaleFault()
    {
        BarHub source = new();
        source.Add(Bars.Take(10).ToList());

        BarHub target = new();
        Bar bar = Bars[0];
        target.Add(bar);

        // repeat one bar until the hub faults
        for (int i = 0; i < 150 && !target.IsFaulted; i++)
        {
            try
            {
                target.Add(bar);
            }
            catch (OverflowException)
            {
                break;
            }
        }

        target.IsFaulted.Should().BeTrue("the setup must fault the hub");

        target.RestoreSnapshot(source.CaptureSnapshot());

        target.IsFaulted.Should().BeFalse();
    }

    [TestMethod]
    public void Capture_AfterPrune_CarriesTheBoundary()
    {
        (BarHub barHub, _) = Chain(Bars.Take(200), maxCacheSize: 150);
        ChainSnapshot snapshot = barHub.CaptureSnapshot().Open();
        NodeRecord record = snapshot.RecordFor(RsiLineage);

        snapshot.PrunedThrough.Should().Be(Bars[49].Timestamp);
        record.PrunedCount.Should().Be(50);
        record.HasPrunedThrough.Should().BeTrue();
        record.PrunedInputs.Should().NotBeEmpty();
        record.PrunedResults.Should().NotBeEmpty();
        record.Leading.Should().BeEmpty("RSI has one result per bar");

        (BarHub unpruned, _) = Chain(Bars.Take(100));
        NodeRecord unprunedRecord = unpruned.CaptureSnapshot().Open().RecordFor(RsiLineage);

        unprunedRecord.PrunedCount.Should().Be(0);
        unprunedRecord.HasPrunedThrough.Should().BeFalse();
        unprunedRecord.PrunedInputs.Should().BeEmpty();
        unprunedRecord.PrunedResults.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_BadRecord_ThrowsAndLeavesTheChainUntouched()
    {
        List<Bar> bars = [.. Bars.Take(200)];
        (BarHub source, _) = Chain(bars, maxCacheSize: 150);
        ChainSnapshot snapshot = source.CaptureSnapshot().Open();
        NodeRecord record = snapshot.RecordFor(RsiLineage);

        // a wider hub keeps more pruned items than RSI(14) holds
        (BarHub wider, _) = Chain(bars, lookback: 40, maxCacheSize: 150);
        NodeRecord widerRecord = wider.CaptureSnapshot().Open().RecordFor("BARS/RSI(40)");

        // pruned items from a chain that pruned further reach into the restored bars
        (BarHub later, _) = Chain(Bars.Take(260), maxCacheSize: 150);
        NodeRecord laterRecord = later.CaptureSnapshot().Open().RecordFor(RsiLineage);

        byte[] reversed = Utf8(ReverseJsonArray(record.PrunedResults));

        // the flag after the version and the pruned count
        byte[] flagTwo = record.Write();
        flagTwo[1 + sizeof(long)] = 2;

        (string Case, byte[] Bad, string Message)[] cases = [
            ("other version", (record with { Version = 1 }).Write(), "*version 1*"),
            ("truncated", record.Write()[..^1], "*shorter*"),
            ("longer", [.. record.Write(), 0], "*longer*"),
            ("empty", [], "*empty*"),
            ("negative pruned count", (record with { PrunedCount = -1 }).Write(), "*negative*"),
            ("more inputs than kept", (record with { PrunedInputs = widerRecord.PrunedInputs }).Write(), "*more items than the 14 pruned provider items RSI(14) keeps*"),
            ("more results than kept", (record with { PrunedResults = widerRecord.PrunedResults }).Write(), "*more items than the 14 pruned results RSI(14) keeps*"),
            ("more inputs than pruned", (record with { PrunedCount = 1 }).Write(), "*more items than the 1 pruned provider items*"),
            ("fewer inputs than kept", (record with { PrunedInputs = [] }).Write(), "*keeps 0 pruned provider items; after 50 pruned, the hub keeps 14*"),
            ("flag that is not 0 or 1", flagTwo, "*flag byte 2*"),
            ("results out of order", (record with { PrunedResults = reversed }).Write(), "*ascending*"),
            ("inputs inside the restored bars", (record with { PrunedInputs = laterRecord.PrunedInputs }).Write(), "*precede*"),
            ("results inside the restored bars", (record with { PrunedResults = laterRecord.PrunedResults }).Write(), "*precede*"),
        ];

        foreach ((string label, byte[] bad, string message) in cases)
        {
            (BarHub barHub, RsiHub rsi) = Chain(bars.Take(60), maxCacheSize: 150);
            byte[] before = barHub.CaptureSnapshot();

            Action restore = () => barHub.RestoreSnapshot(snapshot.WithRecord(RsiLineage, bad));

            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
            barHub.CaptureSnapshot().Should().Equal(before, label);
            rsi.Cache.Should().HaveCount(60, label);
        }

        static string ReverseJsonArray(byte[] json)
        {
            string[] items = [.. System.Text.Json.JsonDocument.Parse(json).RootElement
                .EnumerateArray().Select(static e => e.GetRawText()).Reverse()];
            return $"[{string.Join(",", items)}]";
        }
    }

    [TestMethod]
    public void Capture_RsiRecord_FollowsTheDocumentedLayout()
    {
        // version, pruned count, pruned boundary, three blocks, then the boundary averages and RSI
        (BarHub barHub, _) = Chain(Bars.Take(200), maxCacheSize: 150);
        byte[] record = barHub.CaptureSnapshot().Open().Records.Single().Bytes;

        using MemoryStream stream = new(record);
        using BinaryReader r = new(stream);

        r.ReadByte().Should().Be(2);
        r.ReadInt64().Should().Be(50);
        r.ReadBoolean().Should().BeTrue();
        SnapshotCodec.FromStored(r.ReadInt64()).Should().Be(Bars[49].Timestamp);
        SnapshotItems.ReadBars(r.ReadBytes(r.ReadInt32()), Lookback, string.Empty).Should().Equal(Bars.Skip(50 - Lookback).Take(Lookback));
        SnapshotJson<RsiResult>.Read(r.ReadBytes(r.ReadInt32())).Should().NotBeEmpty();
        r.ReadInt32().Should().Be(0);

        double gain = r.ReadDouble();
        double loss = r.ReadDouble();
        double rsi = r.ReadDouble();
        stream.Position.Should().Be(stream.Length);
        double.IsFinite(gain).Should().BeTrue();
        double.IsFinite(loss).Should().BeTrue();
        rsi.Should().Be(Bars.ToRsi(Lookback)[49].Rsi);
    }

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    [DataRow(DateTimeKind.Unspecified)]
    public void StoredTimestamp_EachKind_RoundTripsTicksAndKind(DateTimeKind kind)
    {
        // DateTime equality ignores the kind, so the kind is asserted on its own
        DateTime timestamp = new(2024, 3, 31, 2, 30, 15, 123, kind);

        DateTime restored = SnapshotCodec.FromStored(SnapshotCodec.ToStored(timestamp));

        restored.Ticks.Should().Be(timestamp.Ticks);
        restored.Kind.Should().Be(kind);
    }

    [TestMethod]
    public void Envelope_LocalPrunedBoundary_RoundTripsTicksAndKind()
    {
        // a local time is kept as its ticks, never converted through the current time zone
        DateTime prunedThrough = new(2024, 10, 27, 2, 30, 0, DateTimeKind.Local);
        ChainSnapshot snapshot = new(ChainSnapshot.CurrentFormatVersion, "BARS", "Bar{}", prunedThrough, Utf8("[]"), []);

        DateTime? restored = ChainSnapshot.Read(snapshot.Write()).PrunedThrough;

        (restored?.Ticks).Should().Be(prunedThrough.Ticks);
        (restored?.Kind).Should().Be(DateTimeKind.Local);
    }

    [TestMethod]
    public void Restore_EmptyInput_Throws()
    {
        BarHub barHub = new();

        Action restore = () => barHub.RestoreSnapshot([]);

        restore.Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void Restore_ThenRebuild_StillMatchesSeries()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();
        (BarHub barHub, RsiHub rsi, _) = StartFromSnapshot(bars);

        rsi.Rebuild();
        barHub.Add(bars.Skip(Split).ToList());

        rsi.Results.IsExactly(bars.ToRsi(Lookback));
    }

    [TestMethod]
    public void Capture_RootHub_IsIdentifiedAsBars()
    {
        BarHub barHub = new();
        barHub.Add(Bars.Take(10).ToList());

        barHub.CaptureSnapshot().Open().RootLineage.Should().Be("BARS");
    }

    [TestMethod]
    public void Restore_ChainedBarHub_ResumesBitExact()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();

        BarHub sourceRoot = new();
        BarHub sourceChained = new(sourceRoot);
        sourceChained.ToEmaHub(20);
        sourceRoot.Add(bars.Take(Split).ToList());

        sourceChained.SnapshotLineage.Should().Be("BARS/BARS");

        BarHub root = new();
        BarHub chained = new(root);
        EmaHub ema = chained.ToEmaHub(20);
        root.RestoreSnapshot(sourceRoot.CaptureSnapshot());

        root.Add(bars.Skip(Split).ToList());

        chained.Results.Should().Equal(bars);
        ema.Results.IsExactly(bars.ToEma(20));
    }

    [TestMethod]
    public void Restore_CustomBarType_ComesBackAsBarWithItsValues()
    {
        // a bar type the library does not know is written as the built-in Bar
        List<OtherBar> custom = [.. Bars.Take(30).Select(static b => new OtherBar(b.Timestamp, b.Open, b.High, b.Low, b.Close, b.Volume))];
        BarHub source = new();
        source.Add(custom);

        BarHub target = new();
        target.RestoreSnapshot(source.CaptureSnapshot());

        target.Cache.Should().AllBeOfType<Bar>();
        target.Cache.Should().Equal(Bars.Take(30));
    }

    [TestMethod]
    public void SupportsSnapshots_BarHubSubclass_IsFalse()
    {
        // a subclass may keep state of its own, which a restore would silently drop
        StatefulBarHub subclass = new();

        subclass.SupportsSnapshots.Should().BeFalse();

        BarHub root = new();
        _ = new StatefulBarHub(root);

        root.SupportsSnapshots.Should().BeFalse();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Restore_DeepChains_MatchAnUninterruptedChainThroughCorrections(bool pruned)
    {
        // several branches and depths off one bar hub, restored from real bytes, then corrected
        // at the cache head, in the middle and at the newest bar
        List<Bar> bars = [.. Bars.Take(400)];
        const int split = 300;
        int? maxCacheSize = pruned ? 150 : null;

        (BarHub uninterruptedBars, StreamHub<IReusable, EmaResult>[] uninterrupted) = Build();
        uninterruptedBars.Add(bars.Take(split).ToList());
        (BarHub restoredBars, StreamHub<IReusable, EmaResult>[] restored) = Build();
        restoredBars.RestoreSnapshot(uninterruptedBars.CaptureSnapshot());

        AssertSame("after restore");

        int head = uninterruptedBars.Cache.Count;
        foreach ((string label, int index) in new[] { ("head", 0), ("middle", head / 2), ("newest", head - 1) })
        {
            Bar revised = Revise((Bar)restoredBars.Results[index], 2m);
            uninterruptedBars.Add(revised);
            restoredBars.Add(revised);
            AssertSame(label);
        }

        uninterruptedBars.Add(bars.Skip(split).ToList());
        restoredBars.Add(bars.Skip(split).ToList());

        AssertSame("after more bars");
        restoredBars.CaptureSnapshot().Should().Equal(uninterruptedBars.CaptureSnapshot());

        (BarHub, StreamHub<IReusable, EmaResult>[]) Build()
        {
            BarHub barHub = new(maxCacheSize);
            RsiHub rsi = barHub.ToRsiHub(Lookback);
            barHub.ToParabolicSarHub();
            barHub.ToKvoHub(34, 55, 13);
            barHub.ToSuperTrendHub(10);
            return (barHub, [
                rsi.ToEmaHub(10),
                rsi.ToSmaHub(5).ToEmaHub(5),
                barHub.ToEmaHub(20).ToEmaHub(20),
                barHub.ToAdxHub(Lookback).ToEmaHub(8)]);
        }

        void AssertSame(string because)
        {
            for (int i = 0; i < restored.Length; i++)
            {
                restored[i].Results.IsExactly(uninterrupted[i].Results, $"{because}, leaf {i}");
            }
        }
    }

    [TestMethod]
    public void EveryHubWithAnIdentity_ThatAdvancesItsBoundary_WritesBoundaryState()
    {
        // state the boundary advances would be lost on restore unless the record carries it
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        Type[] hubs = [.. typeof(BarHub).Assembly.GetTypes()
            .Where(static t => !t.IsAbstract && IsStreamHub(t)
                && Declares(t, "get_SnapshotIdentity") && Declares(t, "AdvanceBoundary"))];

        hubs.Should().NotBeEmpty();

        foreach (Type hub in hubs)
        {
            Declares(hub, "WriteBoundaryState").Should().BeTrue(hub.Name);
            Declares(hub, "ReadBoundaryState").Should().BeTrue(hub.Name);
        }

        static bool Declares(Type type, string method)
        {
            for (Type? t = type; t is not null && !(t.IsGenericType && t.GetGenericTypeDefinition() == typeof(StreamHub<,>)); t = t.BaseType)
            {
                if (t.GetMethods(flags).Any(m => m.Name == method))
                {
                    return true;
                }
            }

            return false;
        }

        static bool IsStreamHub(Type type)
        {
            for (Type? t = type.BaseType; t is not null; t = t.BaseType)
            {
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(StreamHub<,>))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private sealed class StatefulBarHub : BarHub
    {
        public StatefulBarHub()
        {
        }

        public StatefulBarHub(IBarProvider<IBar> provider) : base(provider)
        {
        }

        public int Seen { get; private set; }

        public override void OnAdd(IBar item, bool notify, int? indexHint)
        {
            Seen++;
            base.OnAdd(item, notify, indexHint);
        }
    }

    private sealed class CountingObserver : IStreamObserver<IBar>
    {
        public int Count { get; private set; }

        public bool IsSubscribed => true;

        public void Unsubscribe()
        {
        }

        public void OnAdd(IBar item, bool notify, int? indexHint) => Count++;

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

    private sealed record OtherBar(
        DateTime Timestamp, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume) : IBar
    {
        public double Value => (double)Close;
    }
}
