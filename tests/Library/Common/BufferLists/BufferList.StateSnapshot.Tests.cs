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

    /// <summary>
    /// Gets the windows that lead the list's state, in state order: each one's capacity and the bytes
    /// one item takes. Empty when its state has no window first.
    /// </summary>
    private protected abstract (int Capacity, int ItemSize)[] Windows { get; }

    private static List<Bar> Prefix(int count) => [.. Bars.Take(count)];

    private static List<Bar> Suffix(int count) => [.. Bars.Skip(count)];

    private protected TList Filled(int count, int? maxListSize = null)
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
    public void Capture_AfterRestoringAPrunedList_IsTheSameBytes()
    {
        // the snapshot holds the pruned count, so the same bytes show it came back
        const int maxListSize = 50;
        byte[] snapshot = Filled(Split, maxListSize).CaptureSnapshot();
        ListSnapshot.Parse(snapshot).PrunedCount.Should().Be(Split - maxListSize);

        TList restored = Create();
        restored.MaxListSize = maxListSize;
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
    public void Restore_ResealedWithBadContent_ThrowsAndLeavesTheListUnchanged()
    {
        // these pass the checksum, so the layout checks must catch them; an odd count leaves bitmap padding
        const int odd = Split + 3;
        ListSnapshot parsed = ListSnapshot.Parse(Filled(odd).CaptureSnapshot());
        TList target = Filled(30);
        TResult[] before = [.. target];

        parsed.Config.Should().NotBeEmpty("every list has a constructor parameter");

        List<(string Label, byte[] Bytes)> bad = [
            ("version", (parsed with { Version = 2 }).Write()),
            ("state shape", (parsed with { StateShape = parsed.StateShape + "x" }).Write()),
            ("result shape", (parsed with { ResultShape = parsed.ResultShape + "x" }).Write()),
            ("identity not UTF-8", (parsed with { Identity = [.. parsed.Identity, 0xFF] }).Write()),
            ("configuration", (parsed with { Config = Flip(parsed.Config, 0) }).Write()),
            ("configuration cut", (parsed with { Config = parsed.Config[..^1] }).Write()),
            ("negative pruned count", (parsed with { PrunedCount = -1 }).Write()),
            ("negative count", (parsed with { Count = -1 }).Write()),
            ("pruned count overflow", (parsed with { PrunedCount = int.MaxValue }).Write()),
            ("count past results", (parsed with { Count = parsed.Count + 1 }).Write()),
            ("results cut", (parsed with { Results = parsed.Results[..^1] }).Write()),
            ("results extended", (parsed with { Results = [.. parsed.Results, 0] }).Write()),
            ("timestamp kind", (parsed with { Results = BadTimestampKind(parsed.Results) }).Write()),
            ("bitmap padding", (parsed with { Results = PaddingBitSet(parsed.Results, odd) }).Write()),
            ("state cut", (parsed with { State = parsed.State[..^1] }).Write()),
            ("state extended", (parsed with { State = [.. parsed.State, 0] }).Write()),
            ("bytes after the state", (parsed with { Trailing = [0] }).Write()),
            ("negative block length", ListSnapshot.Seal([.. "FQLS"u8, 1, .. BitConverter.GetBytes(-1)]))];

        for (int w = 0; w < Windows.Length; w++)
        {
            bad.Add(($"window {w} over capacity", (parsed with { State = OverfullWindow(parsed.State, w) }).Write()));
        }

        foreach ((string label, byte[] bytes) in bad)
        {
            Action restore = () => target.RestoreSnapshot(bytes);
            restore.Should().ThrowExactly<InvalidDataException>(label);
            target.Should().Equal(before, label);
        }

        // one window one item over its capacity, with that item's bytes; the windows before and after it stay
        byte[] OverfullWindow(byte[] state, int target)
        {
            List<byte> changed = [];
            int offset = 0;

            for (int w = 0; w < Windows.Length; w++)
            {
                (int capacity, int itemSize) = Windows[w];
                int count = BinaryPrimitives.ReadInt32LittleEndian(state.AsSpan(offset));
                int length = sizeof(int) + (count * itemSize);

                if (w == target)
                {
                    changed.AddRange(BitConverter.GetBytes(capacity + 1));
                    changed.AddRange(new byte[(capacity + 1) * itemSize]);
                }
                else
                {
                    changed.AddRange(state.AsSpan(offset, length).ToArray());
                }

                offset += length;
            }

            changed.AddRange(state[offset..]);
            return [.. changed];
        }

        // the timestamp column leads the results: a kind of 3 is no DateTimeKind
        static byte[] BadTimestampKind(byte[] results)
        {
            byte[] changed = [.. results];
            changed[sizeof(long) - 1] |= 0xC0;
            return changed;
        }

        // the first nullable column's bitmap follows the timestamps
        static byte[] PaddingBitSet(byte[] results, int count)
        {
            byte[] changed = [.. results];
            int bitmap = count * sizeof(long);
            changed[bitmap + ((count + 7) / 8) - 1] |= 0x80;
            return changed;
        }

        static byte[] Flip(byte[] bytes, int index)
        {
            byte[] changed = [.. bytes];
            changed[index] ^= 0x01;
            return changed;
        }
    }

    [TestMethod]
    public void Restore_CountPastAnyArray_ThrowsInvalidData()
    {
        // a list allowed to hold every result: the column lengths must not overflow before the check
        ListSnapshot parsed = ListSnapshot.Parse(Filled(Split).CaptureSnapshot());
        TList target = Create();
        target.MaxListSize = int.MaxValue;

        foreach (int count in new[] { int.MaxValue, int.MaxValue - 3, int.MaxValue - 7 })
        {
            Action restore = () => target.RestoreSnapshot((parsed with { Count = count }).Write());
            restore.Should().ThrowExactly<InvalidDataException>("count {0}", count);
        }
    }

    [TestMethod]
    public void Restore_RepeatedBar_RestoresAsCaptured()
    {
        // a list accepts a repeated bar by default, so a restore must take what a capture wrote
        TList list = Filled(Split);
        Add(list, [Bars[Split - 1]]);
        byte[] snapshot = list.CaptureSnapshot();

        TList restored = Create();
        restored.RestoreSnapshot(snapshot);

        restored.Should().Equal(list);
        restored.CaptureSnapshot().Should().Equal(snapshot);
    }
}

/// <summary>
/// A parsed list snapshot, so a test can change one field and reseal it.
/// </summary>
internal sealed record ListSnapshot(
    byte Version,
    byte[] Identity,
    string StateShape,
    string ResultShape,
    byte[] Config,
    int PrunedCount,
    int Count,
    byte[] Results,
    byte[] State,
    byte[] Trailing)
{
    internal static ListSnapshot Parse(byte[] snapshot)
    {
        ReadOnlySpan<byte> input = snapshot.AsSpan(5, snapshot.Length - 5 - SHA256.HashSizeInBytes);

        byte[] identity = Block(ref input);
        string stateShape = System.Text.Encoding.UTF8.GetString(Block(ref input));
        string resultShape = System.Text.Encoding.UTF8.GetString(Block(ref input));
        byte[] config = Block(ref input);
        int prunedCount = Int32(ref input);
        int count = Int32(ref input);
        byte[] results = Block(ref input);
        byte[] state = Block(ref input);

        return new ListSnapshot(
            snapshot[4], identity, stateShape, resultShape, config, prunedCount, count, results, state, input.ToArray());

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

    internal static byte[] Seal(byte[] body) => [.. body, .. SHA256.HashData(body)];

    internal byte[] Write()
    {
        using MemoryStream stream = new();
        using (BinaryWriter w = new(stream))
        {
            w.Write("FQLS"u8);
            w.Write(Version);
            WriteBlock(w, Identity);
            WriteBlock(w, System.Text.Encoding.UTF8.GetBytes(StateShape));
            WriteBlock(w, System.Text.Encoding.UTF8.GetBytes(ResultShape));
            WriteBlock(w, Config);
            w.Write(PrunedCount);
            w.Write(Count);
            WriteBlock(w, Results);
            WriteBlock(w, State);
            w.Write(Trailing);
        }

        return Seal(stream.ToArray());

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

    // the window holds one value per item
    private protected override (int Capacity, int ItemSize)[] Windows => [(Lookback, sizeof(double))];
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

    // the window holds one value per item
    private protected override (int Capacity, int ItemSize)[] Windows => [(Lookback, sizeof(double))];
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

    // the window holds a gain and a loss per item
    private protected override (int Capacity, int ItemSize)[] Windows => [(Lookback, 2 * sizeof(double))];

    [TestMethod]
    public void Restore_FlagNeitherZeroNorOne_Throws()
    {
        // _isInitialized ends the state
        ListSnapshot parsed = ListSnapshot.Parse(Filled(30).CaptureSnapshot());
        byte[] state = [.. parsed.State];
        state[^1].Should().Be(1);
        state[^1] = 2;

        RsiList target = Create();
        Action restore = () => target.RestoreSnapshot((parsed with { State = state }).Write());

        restore.Should().ThrowExactly<InvalidDataException>();
        target.Should().BeEmpty();
    }
}

[TestClass]
public class BufferListStateSnapshot : TestBase
{
    [TestMethod]
    public void UnsupportedList_Throws()
    {
        // a list of its own, so the test does not move each time a library list joins
        PlainList plain = new();

        plain.SupportsSnapshots.Should().BeFalse();

        Action capture = () => plain.CaptureSnapshot();
        Action restore = () => plain.RestoreSnapshot([]);

        capture.Should().ThrowExactly<NotSupportedException>().WithMessage("*PLAIN*");
        restore.Should().ThrowExactly<NotSupportedException>().WithMessage("*PLAIN*");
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

    private sealed class PlainList : BufferList<EmaResult>
    {
        public PlainList() => Name = "PLAIN";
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

[TestClass]
public class WmaListStateSnapshot : BufferListStateSnapshotCases<WmaList, WmaResult>
{
    private const int Lookback = 10;

    private protected override WmaList Create() => new(Lookback);

    private protected override void Add(WmaList list, IReadOnlyList<Bar> bars) => list.Add(bars);

    private protected override IReadOnlyList<WmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToWma(Lookback);

    private protected override Func<WmaList>[] Variants => [static () => new(Lookback + 1)];

    // empty list, one bar, the last bar before the window fills, the first window, the first slide
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];

    // the window holds one value per item
    private protected override (int Capacity, int ItemSize)[] Windows => [(Lookback, sizeof(double))];
}

[TestClass]
public class SmmaListStateSnapshot : BufferListStateSnapshotCases<SmmaList, SmmaResult>
{
    private const int Lookback = 14;

    private protected override SmmaList Create() => new(Lookback);

    private protected override void Add(SmmaList list, IReadOnlyList<Bar> bars) => list.Add(bars);

    private protected override IReadOnlyList<SmmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToSmma(Lookback);

    private protected override Func<SmmaList>[] Variants => [static () => new(Lookback + 1)];

    // empty list, one bar, the last bar before the SMA seed, the seed, the first increment
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];

    // the window holds one value per item
    private protected override (int Capacity, int ItemSize)[] Windows => [(Lookback, sizeof(double))];
}

[TestClass]
public class VwmaListStateSnapshot : BufferListStateSnapshotCases<VwmaList, VwmaResult>
{
    private const int Lookback = 10;

    private protected override VwmaList Create() => new(Lookback);

    private protected override void Add(VwmaList list, IReadOnlyList<Bar> bars) => list.Add(bars);

    private protected override IReadOnlyList<VwmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToVwma(Lookback);

    private protected override Func<VwmaList>[] Variants => [static () => new(Lookback + 1)];

    // empty list, one bar, the last bar before the window fills, the first window, the first slide
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];

    // the window holds a price and a volume per item
    private protected override (int Capacity, int ItemSize)[] Windows => [(Lookback, 2 * sizeof(double))];
}

[TestClass]
public class HmaListStateSnapshot : BufferListStateSnapshotCases<HmaList, HmaResult>
{
    private const int Lookback = 16;

    private protected override HmaList Create() => new(Lookback);

    private protected override void Add(HmaList list, IReadOnlyList<Bar> bars) => list.Add(bars);

    private protected override IReadOnlyList<HmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToHma(Lookback);

    private protected override Func<HmaList>[] Variants => [static () => new(Lookback + 1)];

    // empty list, one bar, around the half and full WMA windows, around the first HMA (the square-root window after it)
    private protected override int[] WarmupSplits => [
        0, 1, Lookback / 2, (Lookback / 2) + 1, Lookback - 1, Lookback, Lookback + 2, Lookback + 3, Lookback + 4];

    // the full-length and half-length WMA windows, then the square-root window of their difference
    private protected override (int Capacity, int ItemSize)[] Windows => [
        (Lookback, sizeof(double)),
        (Lookback / 2, sizeof(double)),
        ((int)Math.Sqrt(Lookback), sizeof(double))];
}

[TestClass]
public class DynamicListStateSnapshot : BufferListStateSnapshotCases<DynamicList, DynamicResult>
{
    private const int Lookback = 14;
    private const double KFactor = 0.6;

    private protected override DynamicList Create() => new(Lookback, KFactor);

    private protected override void Add(DynamicList list, IReadOnlyList<Bar> bars) => list.Add(bars);

    private protected override IReadOnlyList<DynamicResult> Series(IReadOnlyList<Bar> bars) => bars.ToDynamic(Lookback, KFactor);

    private protected override Func<DynamicList>[] Variants => [
        static () => new(Lookback + 1, KFactor),
        static () => new(Lookback, 0.7)];

    // empty list, the seed bar, the first increments, around the lookback
    private protected override int[] WarmupSplits => [0, 1, 2, Lookback - 1, Lookback, Lookback + 1];

    // two running values and no window
    private protected override (int Capacity, int ItemSize)[] Windows => [];
}
