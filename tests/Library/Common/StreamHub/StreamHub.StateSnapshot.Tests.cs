using System.Globalization;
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

    private static (BarHub Bars, RsiHub Rsi) Chain(IEnumerable<Bar> bars, int lookback = Lookback, int? maxCacheSize = null)
    {
        BarHub barHub = new(maxCacheSize);
        RsiHub rsi = barHub.ToRsiHub(lookback);
        barHub.Add(bars.ToList());
        return (barHub, rsi);
    }

    /// <summary>
    /// Builds a chain restored from snapshots of the first <paramref name="split"/> bars,
    /// with no history replay through the indicator.
    /// </summary>
    private static (BarHub Bars, RsiHub Rsi, RsiHub Source) StartFromSnapshot(
        IReadOnlyList<Bar> bars, int split = Split, int? maxCacheSize = null)
    {
        (BarHub source, RsiHub sourceRsi) = Chain(bars.Take(split), maxCacheSize: maxCacheSize);
        byte[] barSnapshot = source.CaptureSnapshot();
        byte[] rsiSnapshot = sourceRsi.CaptureSnapshot();

        BarHub barHub = new(maxCacheSize);
        RsiHub rsi = barHub.ToRsiHub(Lookback);

        barHub.RestoreSnapshot(barSnapshot);
        rsi.RestoreSnapshot(rsiSnapshot);

        return (barHub, rsi, sourceRsi);
    }

    private static Bar Revise(Bar bar)
        => new(bar.Timestamp, bar.Open, bar.High + 1m, bar.Low, bar.Close + 0.5m, bar.Volume);

    private static byte[] StateOf(RsiHub rsi) => rsi.CaptureSnapshot().Open().State;

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    [TestMethod]
    public void Restore_ResumesBitExact_WithoutReplayingHistory()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();

        (BarHub barHub, RsiHub rsi, RsiHub source) = StartFromSnapshot(bars);

        rsi.Cache.Should().HaveCount(Split);
        rsi.Cache.Should().Equal(source.Cache);

        barHub.Add(bars.Skip(Split).ToList());

        rsi.Results.IsExactly(bars.ToRsi(Lookback));
    }

    [TestMethod]
    public void Capture_ThenMoreBars_SnapshotStillHoldsTheEarlierCache()
    {
        (BarHub barHub, RsiHub rsi) = Chain(Bars.Take(60));
        byte[] barSnapshot = barHub.CaptureSnapshot();
        byte[] rsiSnapshot = rsi.CaptureSnapshot();

        barHub.Add(Bars.Skip(60).Take(20).ToList());

        BarHub targetBars = new();
        RsiHub target = targetBars.ToRsiHub(Lookback);
        targetBars.RestoreSnapshot(barSnapshot);
        target.RestoreSnapshot(rsiSnapshot);

        target.Cache.Should().HaveCount(60);
    }

    [TestMethod]
    public void Restore_WrongHubSettings_Throws()
    {
        (_, RsiHub source) = Chain(Bars.Take(60), 14);
        byte[] snapshot = source.CaptureSnapshot();

        (_, RsiHub other) = Chain(Bars.Take(60), 10);

        Action restore = () => other.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*RSI(14)*RSI(10)*");
    }

    [TestMethod]
    public void Restore_SameHubChainedAfterOtherHubs_Throws()
    {
        // EMA(20) of the closes and EMA(20) of RSI(14) line up bar for bar, so only the lineage tells them apart
        BarHub sourceBars = new();
        EmaHub source = sourceBars.ToEmaHub(20);
        sourceBars.Add(Bars.Take(60).ToList());

        BarHub targetBars = new();
        EmaHub target = targetBars.ToRsiHub(Lookback).ToEmaHub(20);
        targetBars.Add(Bars.Take(60).ToList());
        EmaResult[] before = [.. target.Cache];

        Action restore = () => target.RestoreSnapshot(source.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*for BARS/EMA(20), not BARS/RSI(14)/EMA(20)*");
        target.Cache.Should().Equal(before);
    }

    [TestMethod]
    public void Capture_UnderAnyCulture_RestoresUnderAnother()
    {
        // the display name formats the multiplier with the current culture; the identity does not
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();
        CultureInfo original = CultureInfo.CurrentCulture;
        byte[] barSnapshot, snapshot;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            BarHub sourceBars = new();
            SuperTrendHub source = sourceBars.ToSuperTrendHub(10, 3.5);
            sourceBars.Add(bars.Take(Split).ToList());

            source.Name.Should().Be("SUPERTREND(10,3,5)");
            barSnapshot = sourceBars.CaptureSnapshot();
            snapshot = source.CaptureSnapshot();

            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            BarHub barHub = new();
            SuperTrendHub hub = barHub.ToSuperTrendHub(10, 3.5);
            barHub.RestoreSnapshot(barSnapshot);
            hub.RestoreSnapshot(snapshot);
            barHub.Add(bars.Skip(Split).ToList());

            snapshot.Open().Lineage.Should().Be("BARS/SUPERTREND(10,3.5)");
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
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        byte[] snapshot = (rsi.CaptureSnapshot().Open() with { FormatVersion = 99 }).Write();

        Action restore = () => rsi.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*format 99*");
    }

    [TestMethod]
    public void Restore_OtherResultShape_Throws()
    {
        // a result type that gained, lost, renamed or retyped a member reads as another shape
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open();
        snapshot.ResultShape.Should().Be("RsiResult{Timestamp:DateTime,Rsi:Double?}");

        Action restore = () => rsi.RestoreSnapshot((snapshot with { ResultShape = "RsiResult{Timestamp:DateTime,Rsi:Double}" }).Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*shape*");
    }

    [TestMethod]
    public void Restore_MalformedEnvelope_Throws()
    {
        (BarHub barHub, RsiHub rsi) = Chain(Bars.Take(60));
        byte[] snapshot = rsi.CaptureSnapshot();
        HubSnapshot open = snapshot.Open();
        RsiResult[] before = [.. rsi.Cache];

        // the body is every byte before the checksum; a changed body is sealed again,
        // so the structural checks are reached rather than the checksum
        byte[] body = snapshot[..^SHA256.HashSizeInBytes];

        byte[] otherMagic = [.. snapshot];
        otherMagic[0] = (byte)'X';

        // the length prefix of the lineage claims more bytes than follow
        byte[] longBlock = [.. body];
        BitConverter.GetBytes(int.MaxValue).CopyTo(longBlock, 5);

        // the pruned flag follows the magic, the version and the two strings
        int flagOffset = 5 + 4 + Encoding.UTF8.GetByteCount(open.Lineage) + 4 + Encoding.UTF8.GetByteCount(open.ResultShape);
        body[flagOffset].Should().Be(0);
        byte[] badFlag = [.. body];
        badFlag[flagOffset] = 2;

        (string Case, byte[] Bytes, string Message)[] cases = [
            ("empty", [], "*not a stream hub snapshot*"),
            ("other magic", otherMagic, "*not a stream hub snapshot*"),
            ("shorter than a checksum", snapshot[..8], "*shorter*"),
            ("truncated", snapshot[..^1], "*checksum*"),
            ("trailing byte", [.. snapshot, 0], "*checksum*"),
            ("truncated body", HubSnapshot.Seal(body.AsSpan(..^1)), "*shorter*"),
            ("trailing body byte", HubSnapshot.Seal([.. body, 0]), "*longer*"),
            ("oversized block", HubSnapshot.Seal(longBlock), "*shorter*"),
            ("pruned flag", HubSnapshot.Seal(badFlag), "*flag*"),
        ];

        foreach ((string label, byte[] bytes, string message) in cases)
        {
            Action restore = () => rsi.RestoreSnapshot(bytes);
            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
            rsi.Cache.Should().Equal(before, label);
        }

        barHub.Add(Bars.Skip(60).Take(20).ToList());
        rsi.Results.IsExactly(Bars.Take(80).ToList().ToRsi(Lookback));
    }

    [TestMethod]
    public void Restore_ChangedResultValueOrStateByte_ThrowsChecksumMismatch()
    {
        // a changed value keeps every structural check passing, so only the checksum can refuse it
        (BarHub barHub, RsiHub rsi) = Chain(Bars.Take(60));
        byte[] snapshot = rsi.CaptureSnapshot();
        HubSnapshot open = snapshot.Open();
        RsiResult[] before = [.. rsi.Cache];
        byte[] stateBefore = StateOf(rsi);

        // the last digit of the newest RSI value, just before the closing "}]"
        int resultsAt = snapshot.AsSpan().IndexOf(open.Results);
        int digitAt = resultsAt + open.Results.Length - 3;
        char.IsAsciiDigit((char)snapshot[digitAt]).Should().BeTrue();
        byte[] changedResult = [.. snapshot];
        changedResult[digitAt] = (byte)(snapshot[digitAt] == (byte)'9' ? '8' : snapshot[digitAt] + 1);

        // a middle byte of the average gain, the first double after the state version
        int stateAt = snapshot.AsSpan().LastIndexOf(open.State);
        byte[] changedState = [.. snapshot];
        changedState[stateAt + 1 + 3] ^= 0x01;

        foreach ((string label, byte[] bytes) in new[] { ("result value", changedResult), ("state", changedState) })
        {
            Action restore = () => rsi.RestoreSnapshot(bytes);
            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage("*checksum*", label);
            rsi.Cache.Should().Equal(before, label);
            StateOf(rsi).Should().Equal(stateBefore, label);
        }

        barHub.Add(Bars.Skip(60).Take(20).ToList());
        rsi.Results.IsExactly(Bars.Take(80).ToList().ToRsi(Lookback));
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
    public void Restore_ResultsWithMissingOtherOrRepeatedMembers_Throws()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open();
        RsiResult[] before = [.. rsi.Cache];

        // a result is stored as its timestamp ticks (with the kind in the top bits) and its members
        long ticks = SnapshotCodec.ToStored(Bars[0].Timestamp);
        Encoding.UTF8.GetString(snapshot.Results).Should().StartWith($"[{{\"Timestamp\":{ticks},\"Rsi\":null}}");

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
            byte[] bad = (snapshot with { Results = json }).Write();

            Action restore = () => rsi.RestoreSnapshot(bad);
            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
            rsi.Cache.Should().Equal(before, label);
        }
    }

    [TestMethod]
    public void Restore_RootHubResultsOutOfOrder_Throws()
    {
        List<Bar> bars = [.. Bars.Take(60)];
        BarHub source = new();
        source.Add(bars);
        HubSnapshot snapshot = source.CaptureSnapshot().Open();

        Bar[] reversed = [.. Enumerable.Reverse(bars)];
        Bar[] repeated = [.. bars.Take(30), bars[29], .. bars.Skip(31)];

        foreach ((string label, Bar[] results) in new[] { ("reversed", reversed), ("repeated", repeated) })
        {
            BarHub target = new();
            byte[] bad = (snapshot with { Results = SnapshotJson<Bar>.Write(results) }).Write();

            Action restore = () => target.RestoreSnapshot(bad);
            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage("*ascending*", label);
            target.Cache.Should().BeEmpty(label);
        }
    }

    [TestMethod]
    public void Restore_ProviderNotRestored_Throws()
    {
        (_, RsiHub source) = Chain(Bars.Take(60));
        byte[] snapshot = source.CaptureSnapshot();

        BarHub barHub = new();
        RsiHub rsi = barHub.ToRsiHub(Lookback);

        Action restore = () => rsi.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*provider*");
        rsi.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Capture_UnsupportedHub_Throws()
    {
        BarHub barHub = new();
        WmaHub wma = barHub.ToWmaHub(10);

        wma.SupportsSnapshots.Should().BeFalse();

        Action capture = () => wma.CaptureSnapshot();

        capture.Should().ThrowExactly<NotSupportedException>().WithMessage("*WMA(10)*");
    }

    [TestMethod]
    public void Restore_UnsupportedHub_Throws()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        BarHub barHub = new();
        WmaHub wma = barHub.ToWmaHub(10);

        Action restore = () => wma.RestoreSnapshot(rsi.CaptureSnapshot());

        restore.Should().ThrowExactly<NotSupportedException>().WithMessage("*WMA(10)*");
    }

    [TestMethod]
    public void Restore_MoreResultsThanCacheHolds_Throws()
    {
        BarHub source = new();
        source.Add(Bars.Take(100).ToList());

        BarHub small = new(maxCacheSize: 50);

        Action restore = () => small.RestoreSnapshot(source.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*cache limit*");
        small.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_IntoUsedHub_DropsItsOldLastItem()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();

        // the target has already computed the very next bar, so its last item
        // equals the result the restored hub is about to produce
        (BarHub barHub, RsiHub rsi) = Chain(bars.Take(Split + 1));

        (BarHub source, RsiHub sourceRsi) = Chain(bars.Take(Split));
        barHub.RestoreSnapshot(source.CaptureSnapshot());
        rsi.RestoreSnapshot(sourceRsi.CaptureSnapshot());

        barHub.Add(bars[Split]);

        rsi.Results.Should().HaveCount(Split + 1, "the next bar must not be suppressed as a repeat");
        rsi.Results.IsExactly(bars.Take(Split + 1).ToList().ToRsi(Lookback));
    }

    [TestMethod]
    public void Restore_SameCountOtherLastTimestamp_Throws()
    {
        List<Bar> bars = [.. Bars.Take(61)];
        (_, RsiHub source) = Chain(bars.Take(60));
        byte[] snapshot = source.CaptureSnapshot();

        // same count, but the newest bar is a different day
        (_, RsiHub target) = Chain(bars.Take(59).Append(bars[60]));

        Action restore = () => target.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*line up*");
    }

    [TestMethod]
    public void Restore_SameCountOtherFirstTimestamp_Throws()
    {
        List<Bar> bars = [.. Bars.Take(60)];
        (_, RsiHub source) = Chain(bars);
        byte[] snapshot = source.CaptureSnapshot();

        Bar shifted = new(bars[0].Timestamp.AddHours(1), bars[0].Open, bars[0].High, bars[0].Low, bars[0].Close, bars[0].Volume);
        (_, RsiHub target) = Chain(bars.Skip(1).Prepend(shifted));

        Action restore = () => target.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*line up*");
    }

    [TestMethod]
    public void Restore_SameEndsOtherMiddleTimestamp_Throws()
    {
        // same count, first and last bar: only a check of every timestamp sees the difference
        List<Bar> bars = [.. Bars.Take(60)];
        (_, RsiHub source) = Chain(bars);
        byte[] snapshot = source.CaptureSnapshot();

        List<Bar> other = [.. bars];
        other[30] = bars[30] with { Timestamp = bars[30].Timestamp.AddHours(1) };
        (_, RsiHub target) = Chain(other);
        RsiResult[] before = [.. target.Cache];

        Action restore = () => target.RestoreSnapshot(snapshot);

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*line up*");
        target.Cache.Should().Equal(before);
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
    public void Restore_FailedDecode_LeavesTheHubUntouched()
    {
        (BarHub barHub, RsiHub rsi) = Chain(Bars.Take(60));
        RsiResult[] good = [.. rsi.Cache];
        byte[] goodState = StateOf(rsi);

        // other results (scaled closes change the differences), under a state that cannot decode
        (_, RsiHub other) = Chain(Bars.Take(60).Select(static b => new Bar(
            b.Timestamp, b.Open, b.High, b.Low, b.Close * b.Close / 100m, b.Volume)));
        other.Cache.Should().NotEqual(good);
        byte[] bad = (other.CaptureSnapshot().Open() with { State = [2] }).Write();

        Action restore = () => rsi.RestoreSnapshot(bad);

        restore.Should().ThrowExactly<InvalidDataException>();
        rsi.Cache.Should().Equal(good);
        StateOf(rsi).Should().Equal(goodState);

        // and it still computes correctly afterwards
        barHub.Add(Bars.Skip(60).Take(20).ToList());
        rsi.Results.IsExactly(Bars.Take(80).ToList().ToRsi(Lookback));
    }

    [TestMethod]
    public void Restore_OtherStateVersion_Throws()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open();
        byte[] state = [.. snapshot.State];
        state[0] = 7;

        Action restore = () => rsi.RestoreSnapshot((snapshot with { State = state }).Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*State version 7*");
    }

    [TestMethod]
    public void Restore_TruncatedOrLongState_Throws()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open();

        Action truncated = () => rsi.RestoreSnapshot((snapshot with { State = snapshot.State[..5] }).Write());
        Action extended = () => rsi.RestoreSnapshot((snapshot with { State = [.. snapshot.State, 0] }).Write());

        truncated.Should().ThrowExactly<InvalidDataException>().WithMessage("*shorter*");
        extended.Should().ThrowExactly<InvalidDataException>().WithMessage("*longer*");
    }

    [TestMethod]
    public void Restore_BadRingEntries_ThrowInvalidData()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open();
        int capacity = new RollbackRing<int>().Capacity;

        byte[] Edit(Action<BinaryWriter> tail)
        {
            // version, avgGain, avgLoss, then the ring
            using MemoryStream stream = new();
            using (BinaryWriter w = new(stream))
            {
                w.Write((byte)3);
                w.Write(1.0);
                w.Write(1.0);
                tail(w);
            }

            return stream.ToArray();
        }

        void Entry(BinaryWriter w, long ticks)
        {
            w.Write(ticks);
            w.Write(1.0);
            w.Write(1.0);
        }

        (string Case, byte[] State, string Message)[] cases = [
            ("negative count", Edit(static w => w.Write(-1)), "*count -1 is out of range*"),
            ("count over capacity, complete payload", Edit(w => {
                w.Write(capacity + 1);
                for (int i = 0; i <= capacity; i++)
                {
                    Entry(w, DateTime.UnixEpoch.Ticks + i);
                }
            }), "*count*out of range*"),
            ("ticks below range", Edit(w => {
                w.Write(1);
                Entry(w, -1L);
            }), "*timestamp is out of range*"),
            ("ticks above range", Edit(w => {
                w.Write(1);
                Entry(w, long.MaxValue);
            }), "*timestamp is out of range*"),
        ];

        foreach ((string label, byte[] state, string message) in cases)
        {
            Action restore = () => rsi.RestoreSnapshot((snapshot with { State = state }).Write());
            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
        }
    }

    [TestMethod]
    public void Capture_AfterPrune_CarriesTheBoundary()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(200), maxCacheSize: 150);
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open();

        snapshot.ProviderPrunedCount.Should().Be(50);
        snapshot.PrunedInputs.Should().NotBeEmpty();
        snapshot.PrunedResults.Should().NotBeEmpty();

        (_, RsiHub unpruned) = Chain(Bars.Take(100));
        HubSnapshot unprunedSnapshot = unpruned.CaptureSnapshot().Open();

        unprunedSnapshot.ProviderPrunedCount.Should().Be(0);
        unprunedSnapshot.PrunedInputs.Should().BeEmpty();
        unprunedSnapshot.PrunedResults.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_BadPruneBoundary_ThrowsAndLeavesTheHubUntouched()
    {
        List<Bar> bars = [.. Bars.Take(200)];
        (BarHub source, RsiHub sourceRsi) = Chain(bars, maxCacheSize: 150);
        HubSnapshot snapshot = sourceRsi.CaptureSnapshot().Open();

        // a wider hub keeps more pruned items than RSI(14) holds
        (_, RsiHub wider) = Chain(bars, lookback: 40, maxCacheSize: 150);
        HubSnapshot widerSnapshot = wider.CaptureSnapshot().Open();

        // pruned items from a hub that pruned further sit inside this hub's caches
        (_, RsiHub later) = Chain(Bars.Take(260), maxCacheSize: 150);
        HubSnapshot laterSnapshot = later.CaptureSnapshot().Open();

        byte[] reversed = Utf8(ReverseJsonArray(snapshot.PrunedResults));

        (string Case, HubSnapshot Bad, string Message)[] cases = [
            ("more inputs than kept", snapshot with { PrunedInputs = widerSnapshot.PrunedInputs }, "*keeps at most*"),
            ("more results than kept", snapshot with { PrunedResults = widerSnapshot.PrunedResults }, "*keeps at most*"),
            ("more inputs than pruned", snapshot with { ProviderPrunedCount = 1 }, "*keeps at most*"),
            ("results out of order", snapshot with { PrunedResults = reversed }, "*ascending*"),
            ("inputs inside the provider cache", snapshot with { PrunedInputs = laterSnapshot.PrunedInputs }, "*precede*"),
            ("results inside the cache", snapshot with { PrunedResults = laterSnapshot.PrunedResults }, "*precede*"),
        ];

        foreach ((string label, HubSnapshot bad, string message) in cases)
        {
            BarHub barHub = new(150);
            RsiHub rsi = barHub.ToRsiHub(Lookback);
            barHub.RestoreSnapshot(source.CaptureSnapshot());

            Action restore = () => rsi.RestoreSnapshot(bad.Write());

            restore.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
            rsi.Cache.Should().BeEmpty(label);
        }

        static string ReverseJsonArray(byte[] json)
        {
            string[] items = [.. System.Text.Json.JsonDocument.Parse(json).RootElement
                .EnumerateArray().Select(static e => e.GetRawText()).Reverse()];
            return $"[{string.Join(",", items)}]";
        }
    }

    [TestMethod]
    public void Envelope_NegativeProviderPrunedCount_Throws()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open() with { ProviderPrunedCount = -1 };

        Action read = () => HubSnapshot.Read(snapshot.Write());

        read.Should().ThrowExactly<InvalidDataException>().WithMessage("*negative*");
    }

    [TestMethod]
    public void Capture_RootHub_IsIdentifiedAsBars()
    {
        BarHub barHub = new();
        barHub.Add(Bars.Take(10).ToList());

        barHub.CaptureSnapshot().Open().Lineage.Should().Be("BARS");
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
        HubSnapshot snapshot = new(HubSnapshot.CurrentFormatVersion, "BARS", "Bar{}", prunedThrough, Utf8("[]"), [1], 0, [], []);

        DateTime restored = HubSnapshot.Read(snapshot.Write()).PrunedThrough.Value;

        restored.Ticks.Should().Be(prunedThrough.Ticks);
        restored.Kind.Should().Be(DateTimeKind.Local);
    }

    [TestMethod]
    public void Restore_EmptyInput_Throws()
    {
        BarHub barHub = new();

        Action restore = () => barHub.RestoreSnapshot([]);

        restore.Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void Restore_EmptyState_Throws()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open();

        Action restore = () => rsi.RestoreSnapshot((snapshot with { State = [] }).Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*empty*");
    }

    [TestMethod]
    public void Restore_RootHubWithOtherStateVersion_Throws()
    {
        BarHub source = new();
        source.Add(Bars.Take(10).ToList());
        HubSnapshot snapshot = source.CaptureSnapshot().Open();
        byte[] state = [.. snapshot.State];
        state[0] = 9;

        BarHub target = new();

        Action restore = () => target.RestoreSnapshot((snapshot with { State = state }).Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*State version 9*");
        target.Cache.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_AfterProviderRestore_UnsupportedSubscriberNeedsRebuild()
    {
        IReadOnlyList<Bar> bars = Bars.Take(100).ToList();
        (BarHub source, _) = Chain(bars.Take(60));

        BarHub barHub = new();
        WmaHub wma = barHub.ToWmaHub(10);
        barHub.RestoreSnapshot(source.CaptureSnapshot());

        // the subscriber was not told; it rebuilds from the restored provider
        wma.Cache.Should().BeEmpty();
        wma.Rebuild();
        barHub.Add(bars.Skip(60).ToList());

        wma.Results.IsExactly(bars.ToWma(10));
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
    public void Capture_RsiState_IsVersionThree_AndOlderShapeIsRejected()
    {
        (_, RsiHub rsi) = Chain(Bars.Take(60));
        HubSnapshot snapshot = rsi.CaptureSnapshot().Open();

        snapshot.State[0].Should().Be(3);

        // version 2 held the two averages and the ring, without the prune boundary averages
        byte[] v2 = [2, .. BitConverter.GetBytes(1.0), .. BitConverter.GetBytes(1.0), .. BitConverter.GetBytes(0)];

        Action restore = () => rsi.RestoreSnapshot((snapshot with { State = v2 }).Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*State version 2*");
    }

    [TestMethod]
    public void Restore_GoldenVersionThreeState_DecodesEachField()
    {
        // distinct values in every field, so a reordered layout reads different averages
        List<Bar> bars = [.. Bars.Take(61)];
        (BarHub source, RsiHub sourceRsi) = Chain(bars.Take(60));
        HubSnapshot snapshot = sourceRsi.CaptureSnapshot().Open();

        const double avgGain = 2.0, avgLoss = 0.5, ringGain = 3.0, ringLoss = 0.25, boundaryGain = 4.0, boundaryLoss = 0.125;
        using MemoryStream stream = new();
        using (BinaryWriter w = new(stream))
        {
            w.Write((byte)3);
            w.Write(avgGain);
            w.Write(avgLoss);
            w.Write(1);
            w.Write(bars[59].Timestamp.Ticks);
            w.Write(ringGain);
            w.Write(ringLoss);
            w.Write(boundaryGain);
            w.Write(boundaryLoss);
        }

        byte[] golden = stream.ToArray();

        BarHub barHub = new();
        RsiHub rsi = barHub.ToRsiHub(Lookback);
        barHub.RestoreSnapshot(source.CaptureSnapshot());
        rsi.RestoreSnapshot((snapshot with { State = golden }).Write());

        StateOf(rsi).Should().Equal(golden);

        // the next bar continues from the top-level averages
        barHub.Add(bars[60]);
        rsi.Results[^1].Rsi.Should().Be(NextRsi(avgGain, avgLoss, bars[59], bars[60]));

        // correcting it rolls back to the ring entry
        Bar revised = Revise(bars[60]);
        barHub.Add(revised);
        rsi.Results[^1].Rsi.Should().Be(NextRsi(ringGain, ringLoss, bars[59], revised));

        static double NextRsi(double gain, double loss, Bar prior, Bar bar)
        {
            double change = (double)bar.Close - (double)prior.Close;
            double g = ((gain * (Lookback - 1)) + Math.Max(change, 0)) / Lookback;
            double l = ((loss * (Lookback - 1)) + Math.Max(-change, 0)) / Lookback;
            return 100 - (100 / (1 + (g / l)));
        }
    }

    [TestMethod]
    public void Restore_IntoUsedHub_ReplacesRingEntriesNotJustOverwritesThem()
    {
        // a short snapshot ring leaves slots a restore must not inherit from the used hub
        List<Bar> bars = [.. Bars.Take(60)];
        (_, RsiHub source) = Chain(bars.Take(20));
        byte[] sourceSnapshot = source.CaptureSnapshot();

        // same timestamps, different prices, and more bars than the ring holds
        (BarHub used, RsiHub usedRsi) = Chain(bars.Take(50).Select(static b => new Bar(
            b.Timestamp, b.Open, b.High, b.Low, b.Close * b.Close / 100m, b.Volume)));
        byte[] sourceBars = Chain(bars.Take(20)).Bars.CaptureSnapshot();

        used.RestoreSnapshot(sourceBars);
        usedRsi.RestoreSnapshot(sourceSnapshot);

        StateOf(usedRsi).Should().Equal(sourceSnapshot.Open().State);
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
    public void Capture_ChainedBarHub_IsBoundToItsProvider()
    {
        BarHub root = new();
        BarHub chained = new(root);
        root.Add(Bars.Take(10).ToList());

        chained.Name.Should().Be("BARS");
        byte[] snapshot = chained.CaptureSnapshot();
        snapshot.Open().Lineage.Should().Be("BARS/BARS");

        // a root hub is not chained after anything, so it refuses the chained hub's snapshot
        Action restore = () => new BarHub().RestoreSnapshot(snapshot);
        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*for BARS/BARS, not BARS*");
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
    public void Capture_HubChainedAfterAnUnsupportedHub_IsNotSupported()
    {
        // T3's display name rounds its volume factor, so T3(5, 0.70) and T3(5, 0.74) share it;
        // binding the EMA's snapshot to that name would restore it after the wrong T3
        BarHub barHub = new();
        EmaHub ema = barHub.ToT3Hub(5, 0.74).ToEmaHub(5);
        barHub.Add(Bars.Take(60).ToList());

        ema.SupportsSnapshots.Should().BeFalse();

        Action capture = () => ema.CaptureSnapshot();
        Action restore = () => ema.RestoreSnapshot([0]);

        capture.Should().ThrowExactly<NotSupportedException>().WithMessage("*EMA(5)*chained after*");
        restore.Should().ThrowExactly<NotSupportedException>().WithMessage("*EMA(5)*chained after*");
    }

    [TestMethod]
    public void SupportsSnapshots_BarHubSubclass_IsFalse()
    {
        // a subclass may keep state of its own, which a restore would silently drop
        StatefulBarHub subclass = new();

        subclass.SupportsSnapshots.Should().BeFalse();
        subclass.ToEmaHub(5).SupportsSnapshots.Should().BeFalse();
    }

    [TestMethod]
    public void Restore_ChainedBarHub_ResumesBitExact()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();

        BarHub sourceRoot = new();
        BarHub sourceChained = new(sourceRoot);
        EmaHub sourceEma = sourceChained.ToEmaHub(20);
        sourceRoot.Add(bars.Take(Split).ToList());

        BarHub root = new();
        BarHub chained = new(root);
        EmaHub ema = chained.ToEmaHub(20);
        root.RestoreSnapshot(sourceRoot.CaptureSnapshot());
        chained.RestoreSnapshot(sourceChained.CaptureSnapshot());
        ema.RestoreSnapshot(sourceEma.CaptureSnapshot());

        root.Add(bars.Skip(Split).ToList());

        chained.Results.Should().Equal(bars);
        ema.Results.IsExactly(bars.ToEma(20));
    }

    [TestMethod]
    public void Restore_ChainedDerivedHubWithOtherStateVersion_Throws()
    {
        BarHub barHub = new();
        EmaHub ema = barHub.ToEmaHub(20);
        barHub.Add(Bars.Take(60).ToList());
        EmaResult[] before = [.. ema.Cache];

        HubSnapshot snapshot = ema.CaptureSnapshot().Open();
        snapshot.State.Should().Equal(SnapshotCodec.DerivedStateVersion);

        Action restore = () => ema.RestoreSnapshot((snapshot with { State = [9] }).Write());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*State version 9*");
        ema.Cache.Should().Equal(before);
    }

    private sealed class StatefulBarHub : BarHub
    {
        public int Seen { get; private set; }

        public override void OnAdd(IBar item, bool notify, int? indexHint)
        {
            Seen++;
            base.OnAdd(item, notify, indexHint);
        }
    }

    private sealed record OtherBar(
        DateTime Timestamp, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume) : IBar
    {
        public double Value => (double)Close;
    }
}
