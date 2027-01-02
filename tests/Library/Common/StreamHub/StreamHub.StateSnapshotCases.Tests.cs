using System.Reflection;

// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

/// <summary>
/// Decodes the library-owned snapshot bytes, so a test can read or alter one part of them.
/// </summary>
internal static class SnapshotBytes
{
    internal static ChainSnapshot Open(this byte[] snapshot) => ChainSnapshot.Read(snapshot);

    internal static NodeRecord RecordFor(this ChainSnapshot snapshot, string? lineage)
        => NodeRecord.Parse(snapshot.Records.Single(r => r.Lineage == lineage).Bytes);

    internal static byte[] WithRecord(this ChainSnapshot snapshot, string? lineage, byte[] record)
        => (snapshot with {
            Records = [.. snapshot.Records.Select(r => r.Lineage == lineage ? r with { Bytes = record } : r)]
        }).Write();
}

/// <summary>
/// One hub's record in a chain snapshot, as the library writes it: version, provider pruned count,
/// pruned boundary flag and stored timestamp, the kept pruned inputs, kept pruned results and leading
/// results as length-prefixed blocks, then the hub's own boundary state.
/// </summary>
internal sealed record NodeRecord(
    byte Version,
    long PrunedCount,
    bool HasPrunedThrough,
    long PrunedThrough,
    byte[] PrunedInputs,
    byte[] PrunedResults,
    byte[] Leading,
    byte[] State)
{
    internal static NodeRecord Parse(byte[] bytes)
    {
        using MemoryStream stream = new(bytes);
        using BinaryReader r = new(stream);

        byte version = r.ReadByte();
        long prunedCount = r.ReadInt64();
        bool hasPrunedThrough = r.ReadBoolean();
        long prunedThrough = r.ReadInt64();
        byte[] inputs = r.ReadBytes(r.ReadInt32());
        byte[] results = r.ReadBytes(r.ReadInt32());
        byte[] leading = r.ReadBytes(r.ReadInt32());
        byte[] state = r.ReadBytes((int)(stream.Length - stream.Position));

        return new(version, prunedCount, hasPrunedThrough, prunedThrough, inputs, results, leading, state);
    }

    internal byte[] Write()
    {
        using MemoryStream stream = new();
        using (BinaryWriter w = new(stream))
        {
            w.Write(Version);
            w.Write(PrunedCount);
            w.Write(HasPrunedThrough);
            w.Write(PrunedThrough);
            w.Write(PrunedInputs.Length);
            w.Write(PrunedInputs);
            w.Write(PrunedResults.Length);
            w.Write(PrunedResults);
            w.Write(Leading.Length);
            w.Write(Leading);
            w.Write(State);
        }

        return stream.ToArray();
    }
}

/// <summary>
/// Snapshot behaviour every snapshot-capable hub must keep, each in a chain of its own under a bar hub.
/// The snapshot contract itself is covered once, in <see cref="StateSnapshot"/>; this checks each hub's
/// identity and its prune boundary.
/// </summary>
/// <remarks>
/// The defaults describe a hub that keeps no state beyond its kept items. A hub that writes boundary
/// state overrides <see cref="BoundaryMembers"/>.
/// </remarks>
/// <typeparam name="TIn">Hub input type.</typeparam>
/// <typeparam name="TResult">Hub result type.</typeparam>
public abstract class StateSnapshotCases<TIn, TResult> : TestBase
    where TIn : ISeries
    where TResult : ISeries
{
    private const int Split = 120;

    private protected abstract StreamHub<TIn, TResult> Subscribe(BarHub barHub);

    private protected abstract IReadOnlyList<TResult> Series(IReadOnlyList<Bar> bars);

    /// <summary>
    /// Gets the hub as <see cref="Subscribe"/> builds it, with one constructor parameter changed at a
    /// time: one factory for each parameter after the provider, in the constructor's order.
    /// </summary>
    private protected abstract Func<BarHub, StreamHub<TIn, TResult>>[] Variants { get; }

    /// <summary>
    /// Gets the constructor parameters that do not configure the hub, such as a name for error
    /// messages, so they need no variant.
    /// </summary>
    private protected virtual string[] NonIdentityParameters => [];

    /// <summary>
    /// Gets restore points inside the hub's warmup, where its state is partly unset.
    /// </summary>
    private protected abstract int[] WarmupSplits { get; }

    /// <summary>
    /// Gets the hub's private boundary state members in their encoded order, which pins the byte layout.
    /// </summary>
    private protected virtual string[] BoundaryMembers => [];

    /// <summary>
    /// Gets the member whose entry count the encoding writes right after the boundary members,
    /// or <c>null</c> when the members end the encoding.
    /// </summary>
    private protected virtual string? CountMemberAfterState => null;

    /// <summary>
    /// Gets the number of bytes the encoding writes after the boundary members on an unpruned hub,
    /// when they are not a counted window, such as a flag for a value the hub has not set.
    /// </summary>
    private protected virtual int BytesAfterMembers => 0;

    /// <summary>
    /// Gets the version of the encoding.
    /// </summary>
    private protected virtual byte StateVersion => 1;

    /// <summary>
    /// Gets a provider cache limit short enough that the bar hub prunes.
    /// </summary>
    private protected virtual int PrunedCacheSize => 150;

    private (BarHub Bars, StreamHub<TIn, TResult> Hub) Chain(IEnumerable<Bar> bars, int? maxCacheSize = null)
    {
        BarHub barHub = new(maxCacheSize);
        StreamHub<TIn, TResult> hub = Subscribe(barHub);
        barHub.Add(bars.ToList());
        return (barHub, hub);
    }

    private (BarHub Bars, StreamHub<TIn, TResult> Hub, byte[] Snapshot) StartFromSnapshot(
        IReadOnlyList<Bar> bars, int split = Split, int? maxCacheSize = null)
    {
        (BarHub source, _) = Chain(bars.Take(split), maxCacheSize);
        byte[] snapshot = source.CaptureSnapshot();

        BarHub barHub = new(maxCacheSize);
        StreamHub<TIn, TResult> hub = Subscribe(barHub);
        barHub.RestoreSnapshot(snapshot);

        return (barHub, hub, snapshot);
    }

    private static NodeRecord RecordOf(BarHub barHub, StreamHub<TIn, TResult> hub)
        => barHub.CaptureSnapshot().Open().RecordFor(hub.SnapshotLineage);

    private static Bar Revise(Bar bar, decimal by = 1m)
        => new(bar.Timestamp, bar.Open, bar.High + by, bar.Low, bar.Close + (by / 2), bar.Volume);

    [TestMethod]
    public void SupportsSnapshots_IsTrueOnTheRootOnly()
    {
        BarHub barHub = new();
        StreamHub<TIn, TResult> hub = Subscribe(barHub);

        barHub.SupportsSnapshots.Should().BeTrue();
        hub.SupportsSnapshots.Should().BeFalse("a snapshot is taken from the chain's root");
    }

    [TestMethod]
    public void SnapshotIdentity_EachParameterChanged_IsAnotherIdentity()
    {
        // a parameter left out of the identity lets two differently configured hubs share a record
        StreamHub<TIn, TResult> hub = Subscribe(new BarHub());

        int parameters = hub.GetType()
            .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Max(c => c.GetParameters().Count(p => !IsProvider(p.ParameterType) && !NonIdentityParameters.Contains(p.Name)));
        Variants.Should().HaveCount(parameters, "each constructor parameter after the provider needs a variant");

        string?[] lineages = [hub.SnapshotLineage, .. Variants.Select(static v => v(new BarHub()).SnapshotLineage)];

        lineages.Should().NotContainNulls();
        lineages.Should().OnlyHaveUniqueItems();
    }

    private static bool IsProvider(Type type)
        => type.GetInterfaces().Append(type)
            .Any(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IStreamObservable<>));

    [TestMethod]
    public void Restore_ResumesBitExact()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();

        (BarHub barHub, StreamHub<TIn, TResult> hub, _) = StartFromSnapshot(bars);
        barHub.Add(bars.Skip(Split).ToList());

        hub.Results.IsExactly(Series(bars));
    }

    [TestMethod]
    public void Restore_DuringWarmup_ContinuesBitExact()
    {
        IReadOnlyList<Bar> bars = Bars.Take(100).ToList();

        foreach (int split in WarmupSplits)
        {
            (BarHub barHub, StreamHub<TIn, TResult> hub, byte[] snapshot) = StartFromSnapshot(bars, split);

            barHub.CaptureSnapshot().Should().Equal(snapshot, "split {0} re-captures unchanged", split);

            barHub.Add(bars.Skip(split).ToList());
            hub.Results.IsExactly(Series(bars), "split {0}", split);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Restore_ThenCorrectNewest_MatchesAnUninterruptedChain(bool pruned)
    {
        int? maxCacheSize = pruned ? PrunedCacheSize : null;
        List<Bar> bars = [.. Bars.Take(300)];
        const int split = 220;

        (BarHub uninterruptedBars, StreamHub<TIn, TResult> uninterrupted) = Chain(bars.Take(split), maxCacheSize);
        (BarHub restoredBars, StreamHub<TIn, TResult> restored, _) = StartFromSnapshot(bars, split, maxCacheSize);

        restored.Results.IsExactly(uninterrupted.Results);

        Bar revised = Revise(bars[split - 1]);
        uninterruptedBars.Add(revised);
        restoredBars.Add(revised);

        // compared before more bars arrive: a hub whose state resets on reversal can
        // converge again and prune the difference away
        restored.Results.IsExactly(uninterrupted.Results);

        uninterruptedBars.Add(bars.Skip(split).ToList());
        restoredBars.Add(bars.Skip(split).ToList());

        restored.Results.IsExactly(uninterrupted.Results);
        restoredBars.CaptureSnapshot().Should().Equal(uninterruptedBars.CaptureSnapshot());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(12)]
    [DataRow(75)]
    public void Restore_AfterPrune_ThenCorrectInCache_MatchesAnUninterruptedChain(int cacheOffset)
    {
        // a correction at or near the cache head replays from the prune boundary, which the snapshot carries
        List<Bar> bars = [.. Bars.Take(300)];
        const int split = 240;
        const int maxCacheSize = 150;

        (BarHub uninterruptedBars, StreamHub<TIn, TResult> uninterrupted) = Chain(bars.Take(split), maxCacheSize);
        (BarHub restoredBars, StreamHub<TIn, TResult> restored, _) = StartFromSnapshot(bars, split, maxCacheSize);

        restored.Results.IsExactly(uninterrupted.Results);

        Bar revised = Revise((Bar)restoredBars.Results[cacheOffset]);
        uninterruptedBars.Add(revised);
        restoredBars.Add(revised);

        restored.Results.IsExactly(uninterrupted.Results);

        uninterruptedBars.Add(bars.Skip(split).ToList());
        restoredBars.Add(bars.Skip(split).ToList());

        restored.Results.IsExactly(uninterrupted.Results);
        restoredBars.CaptureSnapshot().Should().Equal(uninterruptedBars.CaptureSnapshot());
    }

    [TestMethod]
    public void Capture_AfterMidTailCorrection_RestoresAndContinues()
    {
        List<Bar> bars = [.. Bars.Take(200)];

        (BarHub source, _) = Chain(bars.Take(Split));
        bars[Split - 5] = Revise(bars[Split - 5]);
        source.Add(bars[Split - 5]);

        BarHub barHub = new();
        StreamHub<TIn, TResult> hub = Subscribe(barHub);
        barHub.RestoreSnapshot(source.CaptureSnapshot());

        bars[Split - 1] = Revise(bars[Split - 1]);
        barHub.Add(bars[Split - 1]);
        barHub.Add(bars.Skip(Split).ToList());

        hub.Results.IsExactly(Series(bars));
    }

    [TestMethod]
    public void Restore_RepeatedNewestUpdates_KeepRollingBack()
    {
        List<Bar> bars = [.. Bars.Take(200)];

        (BarHub barHub, StreamHub<TIn, TResult> hub, _) = StartFromSnapshot(bars);

        for (int tick = 1; tick <= 5; tick++)
        {
            bars[Split - 1] = Revise(bars[Split - 1], tick);
            barHub.Add(bars[Split - 1]);
        }

        barHub.Add(bars.Skip(Split).ToList());

        hub.Results.IsExactly(Series(bars));
    }

    [TestMethod]
    public void Restore_DeepCorrection_FallsBackToReplay()
    {
        List<Bar> bars = [.. Bars.Take(200)];

        (BarHub barHub, StreamHub<TIn, TResult> hub, _) = StartFromSnapshot(bars);
        barHub.Add(bars.Skip(Split).ToList());

        bars[Split - 30] = Revise(bars[Split - 30], 2m);
        barHub.Add(bars[Split - 30]);

        hub.Results.IsExactly(Series(bars));
    }

    [TestMethod]
    public void Restore_IntoUsedChain_ReplacesItsState()
    {
        // same timestamps, different prices: stale rollback state would show in later results
        List<Bar> bars = [.. Bars.Take(200)];
        List<Bar> other = bars.Take(Split)
            .Select(static b => new Bar(b.Timestamp, b.Open + 7m, b.High + 7m, b.Low + 7m, b.Close * 1.3m, b.Volume * 2))
            .ToList();
        (BarHub barHub, StreamHub<TIn, TResult> hub) = Chain(other);

        (BarHub source, _) = Chain(bars.Take(Split));
        barHub.RestoreSnapshot(source.CaptureSnapshot());

        bars[Split - 1] = Revise(bars[Split - 1]);
        barHub.Add(bars[Split - 1]);
        barHub.Add(bars.Skip(Split).ToList());

        hub.Results.IsExactly(Series(bars));
    }

    [TestMethod]
    public void Restore_TruncatedLongOrOtherVersionRecord_ThrowsAndLeavesTheChainUntouched()
    {
        (BarHub source, StreamHub<TIn, TResult> sourceHub) = Chain(Bars.Take(200), PrunedCacheSize);
        ChainSnapshot snapshot = source.CaptureSnapshot().Open();
        string? lineage = sourceHub.SnapshotLineage;
        byte[] record = snapshot.Records.Single(r => r.Lineage == lineage).Bytes;

        byte[] otherVersion = [.. record];
        otherVersion[0]++;

        // the target holds other prices, so a partly applied restore would show
        List<Bar> other = [.. Bars.Take(260)
            .Select(static b => new Bar(b.Timestamp, b.Open + 7m, b.High + 7m, b.Low + 7m, b.Close * 1.3m, b.Volume * 2))];

        (BarHub targetBars, StreamHub<TIn, TResult> target) = Chain(other.Take(Split), PrunedCacheSize);
        byte[] before = targetBars.CaptureSnapshot();

        // a record cut short at each point it is decoded from fails there; a rejected restore changes
        // nothing, so every attempt runs against the same chain
        foreach (byte[] bad in TruncationPoints(record).Select(n => record[..n]).Append([.. record, 0]).Append(otherVersion))
        {
            Action act = () => targetBars.RestoreSnapshot(snapshot.WithRecord(lineage, bad));
            act.Should().ThrowExactly<InvalidDataException>("a record of {0} bytes", bad.Length);

            targetBars.CaptureSnapshot().Should().Equal(before);
            target.IsFaulted.Should().BeFalse();
        }

        targetBars.Add(other.Skip(Split).ToList());
        target.Results.IsExactly(Series(other).TakeLast(target.Results.Count).ToList());

        // each byte of the fixed fields and the hub's own state, and a few inside each item block,
        // since a block is decoded whole
        static IEnumerable<int> TruncationPoints(byte[] record)
        {
            NodeRecord parsed = NodeRecord.Parse(record);
            const int header = 1 + sizeof(long) + 1 + sizeof(long);
            int block = header;
            SortedSet<int> points = [.. Enumerable.Range(0, header)];

            foreach (byte[] items in new[] { parsed.PrunedInputs, parsed.PrunedResults, parsed.Leading })
            {
                points.UnionWith([block, block + 1, block + sizeof(int), block + sizeof(int) + (items.Length / 2)]);
                block += sizeof(int) + items.Length;
            }

            // a long state, such as MAMA's kept steps, is cut at a stride that still lands on every field kind
            int stride = Math.Max(1, (record.Length - block) / 256);
            for (int n = block; n < record.Length; n += stride)
            {
                points.Add(n);
            }

            points.Add(record.Length - 1);
            return points.Where(n => n < record.Length);
        }
    }

    [TestMethod]
    public void Capture_BoundaryState_FollowsTheDocumentedLayout()
    {
        (BarHub barHub, StreamHub<TIn, TResult> hub) = Chain(Bars.Take(Split));

        // distinct values, and one capture per flag set alone, so swapping any two members shows
        string[] flags = [.. BoundaryMembers.Where(n => ReadMember(hub, n) is bool)];
        foreach (string setFlag in flags.Length == 0 ? [string.Empty] : flags)
        {
            using MemoryStream stream = new();
            using (BinaryWriter w = new(stream))
            {
                for (int i = 0; i < BoundaryMembers.Length; i++)
                {
                    string name = BoundaryMembers[i];
                    object value = ReadMember(hub, name) switch {
                        bool => name == setFlag,
                        int => 100 + i,
                        double => 0.5 + i,
                        decimal => 0.5m + i,
                        var other => throw new InvalidOperationException($"{name} is a {other.GetType().Name}.")
                    };

                    WriteMember(hub, name, value);

                    if (value is bool flag)
                    {
                        w.Write(flag);
                    }
                    else if (value is int count)
                    {
                        w.Write(count);
                    }
                    else if (value is decimal amount)
                    {
                        w.Write(amount);
                    }
                    else
                    {
                        w.Write((double)value);
                    }
                }
            }

            byte[] expected = stream.ToArray();
            NodeRecord record = RecordOf(barHub, hub);

            record.Version.Should().Be(StateVersion);
            record.State[..expected.Length].Should().Equal(expected, "flag {0} set alone", setFlag);

            if (CountMemberAfterState is null)
            {
                // nothing else follows the members, so none is missing from the list
                record.State.Should().HaveCount(expected.Length + BytesAfterMembers);
            }
            else
            {
                // the members end where the next count begins, so none is missing from the list
                BitConverter.ToInt32(record.State, expected.Length)
                    .Should().Be(((System.Collections.IEnumerable)ReadMember(hub, CountMemberAfterState)).Cast<object>().Count());
            }
        }
    }

    private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // a dotted name reaches a member of a state object the hub holds; a struct holder is written back
    private static void WriteMember(object hub, string name, object value)
    {
        int dot = name.AsSpan().LastIndexOf('.');
        if (dot > 0)
        {
            string holder = name[..dot];
            object state = ReadMember(hub, holder);
            WriteMember(state, name[(dot + 1)..], value);
            if (state.GetType().IsValueType)
            {
                WriteMember(hub, holder, state);
            }

            return;
        }

        Type type = hub.GetType();

        if (type.GetField(name, MemberFlags) is FieldInfo field)
        {
            field.SetValue(hub, value);
        }
        else
        {
            PropertyInfo? property = type.GetProperty(name, MemberFlags);
            property.Should().NotBeNull();
            property.SetValue(hub, value);
        }
    }

    private static object ReadMember(object hub, string name)
    {
        int dot = name.AsSpan().LastIndexOf('.');
        if (dot > 0)
        {
            return ReadMember(ReadMember(hub, name[..dot]), name[(dot + 1)..]);
        }

        Type type = hub.GetType();

        return type.GetField(name, MemberFlags)?.GetValue(hub)
            ?? type.GetProperty(name, MemberFlags)?.GetValue(hub)
            ?? throw new InvalidOperationException($"{type.Name} has no member {name}.");
    }
}

[TestClass]
public class RsiStateSnapshot : StateSnapshotCases<IReusable, RsiResult>
{
    private const int Lookback = 14;

    private protected override StreamHub<IReusable, RsiResult> Subscribe(BarHub barHub) => barHub.ToRsiHub(Lookback);

    private protected override IReadOnlyList<RsiResult> Series(IReadOnlyList<Bar> bars) => bars.ToRsi(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, RsiResult>>[] Variants
        => [static b => b.ToRsiHub(Lookback + 1)];

    // empty hub, mid-warmup, the last bar before the seed, the seed
    private protected override int[] WarmupSplits => [0, 10, Lookback - 1, Lookback];

    private protected override string[] BoundaryMembers => ["_boundaryGain", "_boundaryLoss", "_boundaryRsi"];

    private protected override byte StateVersion => 2;
}

[TestClass]
public class EmaStateSnapshot : StateSnapshotCases<IReusable, EmaResult>
{
    private const int Lookback = 20;

    private protected override StreamHub<IReusable, EmaResult> Subscribe(BarHub barHub) => barHub.ToEmaHub(Lookback);

    private protected override IReadOnlyList<EmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToEma(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, EmaResult>>[] Variants
        => [static b => b.ToEmaHub(Lookback + 1)];

    // empty hub, mid-warmup, the last bar before the SMA seed, the seed, the first increment
    private protected override int[] WarmupSplits => [0, 10, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class SmaStateSnapshot : StateSnapshotCases<IReusable, SmaResult>
{
    private const int Lookback = 20;

    private protected override StreamHub<IReusable, SmaResult> Subscribe(BarHub barHub) => barHub.ToSmaHub(Lookback);

    private protected override IReadOnlyList<SmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToSma(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, SmaResult>>[] Variants
        => [static b => b.ToSmaHub(Lookback + 1)];

    // empty hub, one bar in the window, the last bar before it fills, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class AdxStateSnapshot : StateSnapshotCases<IBar, AdxResult>
{
    private const int Lookback = 14;

    private protected override StreamHub<IBar, AdxResult> Subscribe(BarHub barHub) => barHub.ToAdxHub(Lookback);

    private protected override IReadOnlyList<AdxResult> Series(IReadOnlyList<Bar> bars) => bars.ToAdx(Lookback);

    private protected override Func<BarHub, StreamHub<IBar, AdxResult>>[] Variants
        => [static b => b.ToAdxHub(Lookback + 1)];

    private protected override string[] BoundaryMembers => [
        "_boundary._periods", "_boundary._isFirstPeriod", "_boundary._prevHigh", "_boundary._prevLow", "_boundary._prevClose",
        "_boundary._prevTrs", "_boundary._prevPdm", "_boundary._prevMdm", "_boundary._prevAdx",
        "_boundary._sumTr", "_boundary._sumPdm", "_boundary._sumMdm", "_boundary._sumDx"];

    private protected override byte StateVersion => 3;

    // first bar, smoothing seed, first ADX, first ADXR
    private protected override int[] WarmupSplits => [0, 1, Lookback, (2 * Lookback) - 1, (3 * Lookback) - 1];
}

[TestClass]
public class KvoStateSnapshot : StateSnapshotCases<IBar, KvoResult>
{
    private const int Fast = 34;
    private const int Slow = 55;
    private const int Signal = 13;

    private protected override StreamHub<IBar, KvoResult> Subscribe(BarHub barHub) => barHub.ToKvoHub(Fast, Slow, Signal);

    private protected override IReadOnlyList<KvoResult> Series(IReadOnlyList<Bar> bars) => bars.ToKvo(Fast, Slow, Signal);

    private protected override Func<BarHub, StreamHub<IBar, KvoResult>>[] Variants => [
        static b => b.ToKvoHub(Fast + 1, Slow, Signal),
        static b => b.ToKvoHub(Fast, Slow + 1, Signal),
        static b => b.ToKvoHub(Fast, Slow, Signal + 1)];

    private protected override string[] BoundaryMembers => [
        "_boundary.PrevHlc", "_boundary.PrevTrend", "_boundary.PrevDm", "_boundary.PrevCm",
        "_boundary.PrevVfFastEma", "_boundary.PrevVfSlowEma", "_boundary.SumVf", "_boundary.Periods"];

    private protected override byte StateVersion => 2;

    // empty hub, HLC basis, trend seed, first volume force, then just after the fast, slow and signal seeds
    private protected override int[] WarmupSplits => [0, 1, 2, 3, Fast + 2, Slow + 2, Slow + Signal + 1];
}

[TestClass]
public class ParabolicSarStateSnapshot : StateSnapshotCases<IBar, ParabolicSarResult>
{
    private protected override StreamHub<IBar, ParabolicSarResult> Subscribe(BarHub barHub) => barHub.ToParabolicSarHub();

    private protected override IReadOnlyList<ParabolicSarResult> Series(IReadOnlyList<Bar> bars) => bars.ToParabolicSar();

    // the defaults are a step of 0.02, a maximum of 0.2, and an initial factor equal to the step
    private protected override Func<BarHub, StreamHub<IBar, ParabolicSarResult>>[] Variants => [
        static b => b.ToParabolicSarHub(0.03, 0.2, 0.02),
        static b => b.ToParabolicSarHub(0.02, 0.3, 0.02),
        static b => b.ToParabolicSarHub(0.02, 0.2, 0.05)];

    private protected override string[] BoundaryMembers => [
        "_boundary._accelerationFactor", "_boundary._extremePoint", "_boundary._priorSar",
        "_boundary._isRising", "_boundary._isInitialized", "_boundary._firstReversalFound"];

    // the prior-bar buffer count follows the members, then the prior bars
    private protected override string CountMemberAfterState => "_boundary.PriorBars";

    // empty hub, first bar, two bars buffered, the buffer rolling, the last bar before the first
    // reversal (AF at its maximum in this data), then the first falling trend, which a lost
    // direction flag would continue as rising
    private protected override int[] WarmupSplits => [0, 1, 2, 3, FirstFallingSplit() - 1, FirstFallingSplit()];

    // a reversal resets the state, so the replay window must not reach one
    private protected override int PrunedCacheSize => 5;

    private static int FirstFallingSplit()
    {
        IReadOnlyList<Bar> bars = Bars.Take(100).ToList();
        IReadOnlyList<ParabolicSarResult> series = bars.ToParabolicSar();

        for (int i = 2; i < series.Count; i++)
        {
            if (series[i].Sar > (double)bars[i].High)
            {
                return i + 1;
            }
        }

        throw new InvalidOperationException("Test data has no falling trend.");
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(3)]
    public void Restore_PriorBarCountOutOfRange_Throws(int count)
    {
        // pruned far enough that the boundary holds two prior bars
        BarHub barHub = new(PrunedCacheSize);
        ParabolicSarHub hub = barHub.ToParabolicSarHub();
        barHub.Add(Bars.Take(50).ToList());
        ChainSnapshot snapshot = barHub.CaptureSnapshot().Open();
        NodeRecord record = snapshot.RecordFor(hub.SnapshotLineage);

        // three doubles and three flags precede the prior-bar count
        const int countOffset = (3 * sizeof(double)) + 3;
        byte[] state = [.. record.State];
        BitConverter.ToInt32(state, countOffset).Should().Be(2);
        BitConverter.GetBytes(count).CopyTo(state, countOffset);

        // one more well-formed pair, so only the count bound can reject it
        byte[] bad = [.. state, .. new byte[2 * sizeof(double)]];

        Action act = () => barHub.RestoreSnapshot(snapshot.WithRecord(hub.SnapshotLineage, (record with { State = bad }).Write()));
        act.Should().ThrowExactly<InvalidDataException>();
    }
}

[TestClass]
public class SuperTrendStateSnapshot : StateSnapshotCases<IBar, SuperTrendResult>
{
    private const int Lookback = 10;

    private protected override StreamHub<IBar, SuperTrendResult> Subscribe(BarHub barHub) => barHub.ToSuperTrendHub(Lookback);

    private protected override IReadOnlyList<SuperTrendResult> Series(IReadOnlyList<Bar> bars) => bars.ToSuperTrend(Lookback);

    private protected override byte StateVersion => 2;

    // the default multiplier is 3
    private protected override Func<BarHub, StreamHub<IBar, SuperTrendResult>>[] Variants => [
        static b => b.ToSuperTrendHub(Lookback + 1, 3),
        static b => b.ToSuperTrendHub(Lookback, 3.5)];

    private protected override string[] BoundaryMembers
        => ["_boundary._isBullish", "_boundary._upperBand", "_boundary._lowerBand", "_boundary.PrevAtr"];

    // warmup with no band yet, the ATR seed, the first smoothed ATR, the last bullish bar before the
    // first flip, then the first bearish trend, which a lost direction flag would continue as bullish
    private protected override int[] WarmupSplits
        => [Lookback, Lookback + 1, Lookback + 2, FirstBearishSplit() - 1, FirstBearishSplit()];

    private static int FirstBearishSplit()
    {
        IReadOnlyList<SuperTrendResult> series = Bars.Take(100).ToList().ToSuperTrend(Lookback);

        for (int i = Lookback; i < series.Count; i++)
        {
            if (series[i].UpperBand is not null)
            {
                return i + 1;
            }
        }

        throw new InvalidOperationException("Test data has no bearish trend.");
    }
}
