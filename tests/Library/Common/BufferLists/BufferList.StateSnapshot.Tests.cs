using System.Buffers.Binary;
using System.Security.Cryptography;

// the buffer list snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0002

namespace BufferLists;

/// <summary>
/// Snapshot behavior every snapshot-capable buffer list must keep: a restored list continues exactly
/// as the captured one would, and a snapshot it cannot hold is rejected with the list unchanged.
/// </summary>
/// <typeparam name="TList">List type.</typeparam>
/// <typeparam name="TResult">Result type.</typeparam>
public abstract class BufferListStateSnapshotCases<TList, TResult> : TestBase
    where TList : BufferList<TResult>
    where TResult : ISeries
{
    private const int Split = 120;

    private protected abstract TList Create();

    private protected abstract void Add(TList list, IReadOnlyList<Bar> bars);

    private protected abstract IReadOnlyList<TResult> Series(IReadOnlyList<Bar> bars);

    /// <summary>
    /// Gets the list as <see cref="Create"/> builds it, with one constructor parameter changed at a time.
    /// </summary>
    private protected abstract Func<TList>[] Variants { get; }

    /// <summary>
    /// Gets restore points inside the list's warmup, where its state is partly unset.
    /// </summary>
    private protected abstract int[] WarmupSplits { get; }

    private static List<Bar> Prefix(int count) => [.. Bars.Take(count)];

    private static List<Bar> Suffix(int count) => [.. Bars.Skip(count)];

    private TList Filled(int count, int? maxListSize = null)
    {
        TList list = Create();
        if (maxListSize is int max)
        {
            list.MaxListSize = max;
        }

        Add(list, Prefix(count));
        return list;
    }

    [TestMethod]
    public void SupportsSnapshots_IsTrue() => Create().SupportsSnapshots.Should().BeTrue();

    [TestMethod]
    public void Restore_AtEachSplit_ContinuesWithSeriesParity()
    {
        IReadOnlyList<TResult> series = Series(Bars);

        foreach (int split in WarmupSplits.Append(Split))
        {
            byte[] snapshot = Filled(split).CaptureSnapshot();

            TList restored = Create();
            restored.RestoreSnapshot(snapshot);
            restored.Should().HaveCount(split, "split {0}", split);

            Add(restored, Suffix(split));
            restored.IsExactly(series);
        }
    }

    [TestMethod]
    public void Restore_PrunedList_ContinuesAsTheUninterruptedList()
    {
        const int maxListSize = 50;

        TList uninterrupted = Filled(Bars.Count, maxListSize);

        TList restored = Create();
        restored.MaxListSize = maxListSize;
        restored.RestoreSnapshot(Filled(Split, maxListSize).CaptureSnapshot());
        Add(restored, Suffix(Split));

        restored.IsExactly(uninterrupted);
        restored.IsExactly(Series(Bars).TakeLast(maxListSize).ToList());
    }

    [TestMethod]
    public void Capture_AfterRestore_IsTheSameBytes()
    {
        byte[] snapshot = Filled(Split).CaptureSnapshot();

        TList restored = Create();
        restored.RestoreSnapshot(snapshot);

        restored.CaptureSnapshot().Should().Equal(snapshot);
    }

    [TestMethod]
    public void Restore_IntoAUsedList_ReplacesItsResultsAndState()
    {
        TList restored = Filled(Split + 30);
        restored.RestoreSnapshot(Filled(Split).CaptureSnapshot());
        Add(restored, Suffix(Split));

        restored.IsExactly(Series(Bars));
    }

    [TestMethod]
    public void Restore_AnotherConfiguration_ThrowsAndLeavesTheListUnchanged()
    {
        Variants.Should().NotBeEmpty("each list has at least one constructor parameter");

        byte[] snapshot = Filled(Split).CaptureSnapshot();

        foreach (Func<TList> variant in Variants)
        {
            TList other = variant();
            Add(other, Prefix(30));
            TResult[] before = [.. other];

            Action restore = () => other.RestoreSnapshot(snapshot);

            restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*Snapshot is for*");
            other.Should().Equal(before);
        }
    }

    [TestMethod]
    public void Restore_MoreResultsThanMaxListSize_Throws()
    {
        TList small = Create();
        small.MaxListSize = Split - 1;

        Action restore = () => small.RestoreSnapshot(Filled(Split).CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*MaxListSize*");
        small.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_ChangedByte_ThrowsAndLeavesTheListUnchanged()
    {
        byte[] snapshot = Filled(Split).CaptureSnapshot();
        TList target = Filled(30);
        TResult[] before = [.. target];

        // every byte of the header, and a stride through the results and state
        for (int i = 0; i < snapshot.Length; i += i < 64 ? 1 : 97)
        {
            byte[] changed = [.. snapshot];
            changed[i] ^= 0x5A;

            Action restore = () => target.RestoreSnapshot(changed);

            restore.Should().ThrowExactly<InvalidDataException>("byte {0} changed", i);
            target.Should().Equal(before);
        }
    }

    [TestMethod]
    public void Restore_TruncatedOrExtended_Throws()
    {
        byte[] snapshot = Filled(Split).CaptureSnapshot();
        TList target = Create();

        foreach (byte[] bad in new[] { snapshot[..^1], snapshot[..5], [], [.. snapshot, 0] })
        {
            Action restore = () => target.RestoreSnapshot(bad);
            restore.Should().ThrowExactly<InvalidDataException>();
        }

        target.Should().BeEmpty();
    }

    [TestMethod]
    public void Restore_ResealedWithBadContent_Throws()
    {
        // these pass the checksum, so the layout checks must catch them
        byte[] snapshot = Filled(Split).CaptureSnapshot();
        ListSnapshot parsed = ListSnapshot.Parse(snapshot);
        TList target = Filled(30);
        TResult[] before = [.. target];

        byte[][] bad = [
            (parsed with { Version = 2 }).Write(),
            (parsed with { StateShape = parsed.StateShape + "x" }).Write(),
            (parsed with { ResultShape = parsed.ResultShape + "x" }).Write(),
            (parsed with { PrunedCount = -1 }).Write(),
            (parsed with { Count = -1 }).Write(),
            (parsed with { Count = parsed.Count + 1 }).Write(),
            (parsed with { Results = parsed.Results[..^1] }).Write(),
            (parsed with { State = parsed.State[..^1] }).Write(),
            (parsed with { State = [.. parsed.State, 0] }).Write(),
            (parsed with { State = OverfullWindow(parsed.State) }).Write(),
            (parsed with { Results = ReversedTimestamps(parsed.Results, parsed.Count) }).Write()];

        for (int i = 0; i < bad.Length; i++)
        {
            Action restore = () => target.RestoreSnapshot(bad[i]);
            restore.Should().ThrowExactly<InvalidDataException>("case {0}", i);
            target.Should().Equal(before);
        }

        // the window leads every list's state here: a count above its capacity is refused
        static byte[] OverfullWindow(byte[] state)
        {
            byte[] changed = [.. state];
            BinaryPrimitives.WriteInt32LittleEndian(changed, 100_000);
            return changed;
        }

        // the timestamp column leads the results: swap the first two, so they are out of order
        static byte[] ReversedTimestamps(byte[] results, int count)
        {
            count.Should().BeGreaterThan(1);
            byte[] changed = [.. results];
            results.AsSpan(0, sizeof(long)).CopyTo(changed.AsSpan(sizeof(long)));
            results.AsSpan(sizeof(long), sizeof(long)).CopyTo(changed);
            return changed;
        }
    }
}

/// <summary>
/// A parsed list snapshot, so a test can change one field and reseal it.
/// </summary>
internal sealed record ListSnapshot(
    byte Version,
    string Identity,
    string StateShape,
    string ResultShape,
    int PrunedCount,
    int Count,
    byte[] Results,
    byte[] State)
{
    internal static ListSnapshot Parse(byte[] snapshot)
    {
        ReadOnlySpan<byte> input = snapshot.AsSpan(5, snapshot.Length - 5 - SHA256.HashSizeInBytes);

        string identity = System.Text.Encoding.UTF8.GetString(Block(ref input));
        string stateShape = System.Text.Encoding.UTF8.GetString(Block(ref input));
        string resultShape = System.Text.Encoding.UTF8.GetString(Block(ref input));
        int prunedCount = Int32(ref input);
        int count = Int32(ref input);
        byte[] results = Block(ref input);
        byte[] state = Block(ref input);

        return new ListSnapshot(snapshot[4], identity, stateShape, resultShape, prunedCount, count, results, state);

        static int Int32(ref ReadOnlySpan<byte> input)
        {
            int value = BinaryPrimitives.ReadInt32LittleEndian(input);
            input = input[sizeof(int)..];
            return value;
        }

        static byte[] Block(ref ReadOnlySpan<byte> input)
        {
            int length = Int32(ref input);
            byte[] block = input[..length].ToArray();
            input = input[length..];
            return block;
        }
    }

    internal byte[] Write()
    {
        using MemoryStream stream = new();
        using (BinaryWriter w = new(stream))
        {
            w.Write("FQLS"u8);
            w.Write(Version);
            WriteBlock(w, System.Text.Encoding.UTF8.GetBytes(Identity));
            WriteBlock(w, System.Text.Encoding.UTF8.GetBytes(StateShape));
            WriteBlock(w, System.Text.Encoding.UTF8.GetBytes(ResultShape));
            w.Write(PrunedCount);
            w.Write(Count);
            WriteBlock(w, Results);
            WriteBlock(w, State);
        }

        byte[] body = stream.ToArray();
        return [.. body, .. SHA256.HashData(body)];

        static void WriteBlock(BinaryWriter w, byte[] block)
        {
            w.Write(block.Length);
            w.Write(block);
        }
    }
}

[TestClass]
public class EmaListStateSnapshot : BufferListStateSnapshotCases<EmaList, EmaResult>
{
    private const int Lookback = 20;

    private protected override EmaList Create() => new(Lookback);

    private protected override void Add(EmaList list, IReadOnlyList<Bar> bars) => list.Add(bars);

    private protected override IReadOnlyList<EmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToEma(Lookback);

    private protected override Func<EmaList>[] Variants => [static () => new(Lookback + 1)];

    // empty list, mid-warmup, the last bar before the SMA seed, the seed, the first increment
    private protected override int[] WarmupSplits => [0, 1, 10, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class SmaListStateSnapshot : BufferListStateSnapshotCases<SmaList, SmaResult>
{
    private const int Lookback = 20;

    private protected override SmaList Create() => new(Lookback);

    private protected override void Add(SmaList list, IReadOnlyList<Bar> bars) => list.Add(bars);

    private protected override IReadOnlyList<SmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToSma(Lookback);

    private protected override Func<SmaList>[] Variants => [static () => new(Lookback + 1)];

    // empty list, one bar, the last bar before the window fills, the first window, the first slide
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class RsiListStateSnapshot : BufferListStateSnapshotCases<RsiList, RsiResult>
{
    private const int Lookback = 14;

    private protected override RsiList Create() => new(Lookback);

    private protected override void Add(RsiList list, IReadOnlyList<Bar> bars) => list.Add(bars);

    private protected override IReadOnlyList<RsiResult> Series(IReadOnlyList<Bar> bars) => bars.ToRsi(Lookback);

    private protected override Func<RsiList>[] Variants => [static () => new(Lookback + 1)];

    // empty list, the first value, the first change, around the seed, the first smoothed value
    private protected override int[] WarmupSplits => [0, 1, 2, Lookback - 1, Lookback, Lookback + 1, Lookback + 2];
}

[TestClass]
public class BufferListStateSnapshot : TestBase
{
    [TestMethod]
    public void UnsupportedList_Throws()
    {
        WmaList wma = new(10);

        wma.SupportsSnapshots.Should().BeFalse();

        Action capture = () => wma.CaptureSnapshot();
        Action restore = () => wma.RestoreSnapshot([]);

        capture.Should().ThrowExactly<NotSupportedException>().WithMessage("*WMA(10)*");
        restore.Should().ThrowExactly<NotSupportedException>().WithMessage("*WMA(10)*");
    }

    [TestMethod]
    public void SubclassOfASupportedList_IsNotSupported()
    {
        // a subclass may keep state of its own, which a restore would silently drop
        CountingEmaList subclass = new();

        subclass.SupportsSnapshots.Should().BeFalse();

        Action capture = () => subclass.CaptureSnapshot();
        capture.Should().ThrowExactly<NotSupportedException>();
    }

    [TestMethod]
    public void Restore_SnapshotOfAnotherListType_Throws()
    {
        SmaList sma = new(20) { Bars.Take(50).ToList() };
        EmaList ema = new(20);

        Action restore = () => ema.RestoreSnapshot(sma.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*SMA(20)*EMA(20)*");
    }

    [TestMethod]
    public void Restore_NotAListSnapshot_Throws()
    {
        BarHub hub = new();
        hub.Add(Bars.Take(10).ToList());
#pragma warning disable FQSI0001
        byte[] chain = hub.CaptureSnapshot();
#pragma warning restore FQSI0001

        EmaList ema = new(20);
        Action restore = () => ema.RestoreSnapshot(chain);

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*not a buffer list snapshot*");
    }

    private sealed class CountingEmaList() : EmaList(20)
    {
        public int Seen { get; private set; }

        public new void Add(DateTime timestamp, double value)
        {
            Seen++;
            base.Add(timestamp, value);
        }
    }
}
