using System.Reflection;

// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

/// <summary>
/// Decodes the library-owned snapshot bytes, so a test can read or alter one part of them.
/// </summary>
internal static class SnapshotBytes
{
    internal static HubSnapshot Open(this byte[] snapshot) => HubSnapshot.Read(snapshot);
}

/// <summary>
/// Snapshot behaviour every snapshot-capable bar hub must keep. The snapshot contract itself
/// is covered once, in <see cref="StateSnapshot"/>; this checks each hub's own state.
/// </summary>
/// <remarks>
/// The defaults describe a hub that derives its state on restore: its state is the version byte
/// alone. A hub with its own encoding overrides <see cref="StateVersion"/> and <see cref="StateMembers"/>.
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
    /// Gets restore points inside the hub's warmup, where its state is partly unset.
    /// </summary>
    private protected abstract int[] WarmupSplits { get; }

    /// <summary>
    /// Gets the hub's state version, the first byte of its encoded state.
    /// </summary>
    private protected virtual byte StateVersion => 1;

    /// <summary>
    /// Gets the hub's private state members in their encoded order, which pins the byte layout.
    /// </summary>
    private protected virtual string[] StateMembers => [];

    /// <summary>
    /// Gets a provider cache limit short enough that a replay from the pruned provider
    /// reaches a different state than the restored rollback ring.
    /// </summary>
    private protected virtual int PrunedCacheSize => 150;

    private (BarHub Bars, StreamHub<TIn, TResult> Hub) Chain(IEnumerable<Bar> bars, int? maxCacheSize = null)
    {
        BarHub barHub = new(maxCacheSize);
        StreamHub<TIn, TResult> hub = Subscribe(barHub);
        barHub.Add(bars.ToList());
        return (barHub, hub);
    }

    private (BarHub Bars, StreamHub<TIn, TResult> Hub, HubSnapshot Snapshot) StartFromSnapshot(
        IReadOnlyList<Bar> bars, int split = Split, int? maxCacheSize = null)
    {
        (BarHub source, StreamHub<TIn, TResult> sourceHub) = Chain(bars.Take(split), maxCacheSize);
        byte[] barSnapshot = source.CaptureSnapshot();
        byte[] snapshot = sourceHub.CaptureSnapshot();

        BarHub barHub = new(maxCacheSize);
        StreamHub<TIn, TResult> hub = Subscribe(barHub);
        barHub.RestoreSnapshot(barSnapshot);
        hub.RestoreSnapshot(snapshot);

        return (barHub, hub, snapshot.Open());
    }

    private static byte[] StateOf(StreamHub<TIn, TResult> hub) => hub.CaptureSnapshot().Open().State;

    private static Bar Revise(Bar bar, decimal by = 1m)
        => new(bar.Timestamp, bar.Open, bar.High + by, bar.Low, bar.Close + (by / 2), bar.Volume);

    [TestMethod]
    public void SupportsSnapshots_IsTrue()
        => Subscribe(new BarHub()).SupportsSnapshots.Should().BeTrue();

    [TestMethod]
    public void SnapshotIdentity_EachParameterChanged_IsAnotherIdentity()
    {
        // a parameter left out of the identity lets two differently configured hubs share a snapshot
        StreamHub<TIn, TResult> hub = Subscribe(new BarHub());

        int parameters = hub.GetType()
            .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Max(static c => c.GetParameters().Count(static p => !IsProvider(p.ParameterType)));
        Variants.Should().HaveCount(parameters, "each constructor parameter after the provider needs a variant");

        string[] lineages = [hub.SnapshotLineage, .. Variants.Select(static v => v(new BarHub()).SnapshotLineage)];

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
            (BarHub barHub, StreamHub<TIn, TResult> hub, HubSnapshot snapshot) = StartFromSnapshot(bars, split);

            StateOf(hub).Should().Equal(snapshot.State, "split {0} re-encodes unchanged", split);

            barHub.Add(bars.Skip(split).ToList());
            hub.Results.IsExactly(Series(bars), "split {0}", split);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Restore_ThenCorrectNewest_MatchesAnUninterruptedChain(bool pruned)
    {
        // a pruned provider is where a replay from the provider differs from the restored ring
        int? maxCacheSize = pruned ? PrunedCacheSize : null;
        List<Bar> bars = [.. Bars.Take(300)];
        const int split = 220;

        (BarHub uninterruptedBars, StreamHub<TIn, TResult> uninterrupted) = Chain(bars.Take(split), maxCacheSize);
        (BarHub restoredBars, StreamHub<TIn, TResult> restored, _) = StartFromSnapshot(bars, split, maxCacheSize);

        Bar revised = Revise(bars[split - 1]);
        uninterruptedBars.Add(revised);
        restoredBars.Add(revised);

        // compared before more bars arrive: a hub whose state resets on reversal can
        // converge again and prune the difference away
        restored.Results.IsExactly(uninterrupted.Results);

        uninterruptedBars.Add(bars.Skip(split).ToList());
        restoredBars.Add(bars.Skip(split).ToList());

        restored.Results.IsExactly(uninterrupted.Results);
        restoredBars.Cache.Should().Equal(uninterruptedBars.Cache);
        StateOf(restored).Should().Equal(StateOf(uninterrupted));
    }

    [TestMethod]
    public void Capture_AfterMidTailCorrection_RestoresAndContinues()
    {
        // a correction behind the newest bar replays later bars, so the ring is no longer ascending
        List<Bar> bars = [.. Bars.Take(200)];

        (BarHub source, StreamHub<TIn, TResult> sourceHub) = Chain(bars.Take(Split));
        bars[Split - 5] = Revise(bars[Split - 5]);
        source.Add(bars[Split - 5]);

        byte[] snapshot = sourceHub.CaptureSnapshot();

        BarHub barHub = new();
        StreamHub<TIn, TResult> hub = Subscribe(barHub);
        barHub.RestoreSnapshot(source.CaptureSnapshot());
        hub.RestoreSnapshot(snapshot);

        StateOf(hub).Should().Equal(snapshot.Open().State);

        // a newest-bar correction now resolves from the restored, non-ascending ring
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
    public void Restore_IntoUsedHub_ReplacesItsRollbackState()
    {
        // same timestamps, different prices: a stale rollback entry would restore the wrong state
        List<Bar> bars = [.. Bars.Take(200)];
        List<Bar> other = bars.Take(Split)
            .Select(static b => new Bar(b.Timestamp, b.Open + 7m, b.High + 7m, b.Low + 7m, b.Close * 1.3m, b.Volume * 2))
            .ToList();
        (BarHub barHub, StreamHub<TIn, TResult> hub) = Chain(other);

        (BarHub source, StreamHub<TIn, TResult> sourceHub) = Chain(bars.Take(Split));
        barHub.RestoreSnapshot(source.CaptureSnapshot());
        hub.RestoreSnapshot(sourceHub.CaptureSnapshot());

        bars[Split - 1] = Revise(bars[Split - 1]);
        barHub.Add(bars[Split - 1]);
        barHub.Add(bars.Skip(Split).ToList());

        hub.Results.IsExactly(Series(bars));
    }

    [TestMethod]
    public void Restore_TruncatedOrOtherVersionState_Throws()
    {
        (_, StreamHub<TIn, TResult> source) = Chain(Bars.Take(Split));
        HubSnapshot snapshot = source.CaptureSnapshot().Open();
        byte[] state = snapshot.State;

        byte[] otherVersion = [.. state];
        otherVersion[0]++;

        // the target holds other prices, so a partly applied state would show
        List<Bar> other = [.. Bars.Take(200)
            .Select(static b => new Bar(b.Timestamp, b.Open + 7m, b.High + 7m, b.Low + 7m, b.Close * 1.3m, b.Volume * 2))];

        foreach (byte[] bad in new[] { state[..^1], [.. state, 0], otherVersion })
        {
            (BarHub targetBars, StreamHub<TIn, TResult> target) = Chain(other.Take(Split));
            byte[] before = StateOf(target);
            TResult[] cacheBefore = [.. target.Cache];

            Action act = () => target.RestoreSnapshot((snapshot with { State = bad }).Write());
            act.Should().ThrowExactly<InvalidDataException>();

            StateOf(target).Should().Equal(before);
            target.Cache.Should().Equal(cacheBefore);

            targetBars.Add(other.Skip(Split).ToList());
            target.Results.IsExactly(Series(other));
        }
    }

    [TestMethod]
    public void Capture_State_FollowsTheDocumentedLayout()
    {
        (_, StreamHub<TIn, TResult> hub) = Chain(Bars.Take(Split));

        // distinct doubles, and one capture per flag set alone, so swapping any two members shows
        string[] flags = [.. StateMembers.Where(n => SnapshotMemberAccess.ReadMember(hub, n) is bool)];
        foreach (string setFlag in flags.Length == 0 ? [string.Empty] : flags)
        {
            using MemoryStream stream = new();
            using (BinaryWriter w = new(stream))
            {
                w.Write(StateVersion);

                for (int i = 0; i < StateMembers.Length; i++)
                {
                    string name = StateMembers[i];
                    object value = SnapshotMemberAccess.ReadMember(hub, name) switch {
                        bool => name == setFlag,
                        int => 100 + i,
                        double => 0.5 + i,
                        object other => throw new InvalidOperationException($"{name} is a {other.GetType().Name}.")
                    };

                    SnapshotMemberAccess.WriteMember(hub, name, value);

                    if (value is bool flag)
                    {
                        w.Write(flag);
                    }
                    else if (value is int count)
                    {
                        w.Write(count);
                    }
                    else
                    {
                        w.Write((double)value);
                    }
                }
            }

            byte[] expected = stream.ToArray();
            byte[] state = StateOf(hub);

            state[..expected.Length].Should().Equal(expected, "flag {0} set alone", setFlag);

            if (CountMemberAfterState is null)
            {
                // nothing follows the members, so none is missing from the list
                state.Should().HaveCount(expected.Length);
            }
            else
            {
                // the members end where the next count begins, so none is missing from the list
                BitConverter.ToInt32(state, expected.Length).Should().Be(CountOf(SnapshotMemberAccess.ReadMember(hub, CountMemberAfterState)));
            }
        }
    }

    /// <summary>
    /// Gets the member whose entry count the encoding writes right after the state members,
    /// or <c>null</c> when the state members end the encoding, as for a hub that derives its state.
    /// </summary>
    private protected virtual string CountMemberAfterState => StateMembers.Length == 0 ? null : "_rollback";

    private static int CountOf(object collection) => collection switch {
        System.Collections.ICollection items => items.Count,
        _ => ((System.Collections.IEnumerable)collection.GetType()
            .GetMethod("Entries", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(collection, null)).Cast<object>().Count()
    };
}

/// <summary>
/// Reads and writes state members for snapshot layout tests.
/// </summary>
internal static class SnapshotMemberAccess
{
    private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // a dotted name reaches a member of a state object the hub holds; a struct holder is written back
    internal static void WriteMember(object hub, string name, object value)
    {
        ArgumentNullException.ThrowIfNull(name);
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
        else if (type.GetProperty(name, MemberFlags) is PropertyInfo property)
        {
            property.SetValue(hub, value);
        }
        else
        {
            throw new InvalidOperationException($"{type.Name} has no member {name}.");
        }
    }

    internal static object ReadMember(object hub, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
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
public class SnapshotMemberAccessTests : TestBase
{
    [TestMethod]
    public void ReadAndWriteMember_DirectAndNestedPaths_PreserveValues()
    {
        MemberFixture fixture = new();

        SnapshotMemberAccess.ReadMember(fixture, "Value").Should().Be(7);
        SnapshotMemberAccess.ReadMember(fixture, "State.Leaf.Value").Should().Be(11);

        SnapshotMemberAccess.WriteMember(fixture, "Value", 17);
        SnapshotMemberAccess.WriteMember(fixture, "State.Leaf.Value", 23);

        fixture.Value.Should().Be(17);
        fixture.State.Leaf.Value.Should().Be(23);
        SnapshotMemberAccess.ReadMember(fixture, "Value").Should().Be(17);
        SnapshotMemberAccess.ReadMember(fixture, "State.Leaf.Value").Should().Be(23);
    }

    [TestMethod]
    public void ReadAndWriteMember_NullName_Throws()
    {
        MemberFixture fixture = new();

        Action read = () => SnapshotMemberAccess.ReadMember(fixture, null);
        Action write = () => SnapshotMemberAccess.WriteMember(fixture, null, 23);

        read.Should().ThrowExactly<ArgumentNullException>().WithParameterName("name");
        write.Should().ThrowExactly<ArgumentNullException>().WithParameterName("name");
        fixture.Value.Should().Be(7);
        fixture.State.Leaf.Value.Should().Be(11);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(".Value")]
    [DataRow("State.")]
    [DataRow("State..Leaf")]
    [DataRow("State\uFF0ELeaf")]
    public void ReadAndWriteMember_InvalidPath_DoesNotResolve(string name)
    {
        MemberFixture fixture = new();

        Action read = () => SnapshotMemberAccess.ReadMember(fixture, name);
        Action write = () => SnapshotMemberAccess.WriteMember(fixture, name, 23);

        read.Should().ThrowExactly<InvalidOperationException>();
        write.Should().ThrowExactly<InvalidOperationException>();
        fixture.Value.Should().Be(7);
        fixture.State.Leaf.Value.Should().Be(11);
    }

    private sealed class MemberFixture
    {
        public int Value { get; set; } = 7;

        public NestedState State { get; set; } = new(new LeafState(11));
    }

    private record struct NestedState(LeafState Leaf);

    private record struct LeafState(int Value);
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

    private protected override byte StateVersion => 2;

    private protected override string[] StateMembers => ["_avgGain", "_avgLoss"];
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

    private protected override byte StateVersion => 2;

    private protected override string[] StateMembers => [
        "_state._periods", "_state._isFirstPeriod", "_state._prevHigh", "_state._prevLow", "_state._prevClose",
        "_state._prevTrs", "_state._prevPdm", "_state._prevMdm", "_state._prevAdx",
        "_state._sumTr", "_state._sumPdm", "_state._sumMdm", "_state._sumDx"];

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

    private protected override byte StateVersion => 2;

    private protected override string[] StateMembers => [
        "_state.PrevHlc", "_state.PrevTrend", "_state.PrevDm", "_state.PrevCm",
        "_state.PrevVfFastEma", "_state.PrevVfSlowEma", "_state.SumVf", "_state.Periods"];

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

    private protected override byte StateVersion => 1;

    private protected override string[] StateMembers => [
        "_state._accelerationFactor", "_state._extremePoint", "_state._priorSar",
        "_state._isRising", "_state._isInitialized", "_state._firstReversalFound"];

    // the prior-bar buffer count follows the members, ahead of the ring
    private protected override string CountMemberAfterState => "_state.PriorBars";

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
        BarHub barHub = new();
        ParabolicSarHub hub = barHub.ToParabolicSarHub();
        barHub.Add(Bars.Take(50).ToList());
        HubSnapshot snapshot = hub.CaptureSnapshot().Open();

        // version, three doubles and three flags precede the prior-bar count
        const int countOffset = 1 + (3 * sizeof(double)) + 3;
        byte[] state = [.. snapshot.State];
        BitConverter.ToInt32(state, countOffset).Should().Be(2);
        BitConverter.GetBytes(count).CopyTo(state, countOffset);

        // one more well-formed pair, so only the count bound can reject it
        const int ringOffset = countOffset + sizeof(int) + (2 * 2 * sizeof(double));
        byte[] bad = [.. state[..ringOffset], .. new byte[2 * sizeof(double)], .. state[ringOffset..]];

        Action act = () => hub.RestoreSnapshot((snapshot with { State = bad }).Write());
        act.Should().ThrowExactly<InvalidDataException>();
    }
}

[TestClass]
public class SuperTrendStateSnapshot : StateSnapshotCases<IBar, SuperTrendResult>
{
    private const int Lookback = 10;

    private protected override StreamHub<IBar, SuperTrendResult> Subscribe(BarHub barHub) => barHub.ToSuperTrendHub(Lookback);

    private protected override IReadOnlyList<SuperTrendResult> Series(IReadOnlyList<Bar> bars) => bars.ToSuperTrend(Lookback);

    // the default multiplier is 3
    private protected override Func<BarHub, StreamHub<IBar, SuperTrendResult>>[] Variants => [
        static b => b.ToSuperTrendHub(Lookback + 1, 3),
        static b => b.ToSuperTrendHub(Lookback, 3.5)];

    private protected override byte StateVersion => 1;

    private protected override string[] StateMembers => ["_state._isBullish", "_state._upperBand", "_state._lowerBand", "_state.PrevAtr"];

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
