// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class StochRsiStateSnapshot : StateSnapshotCases<IReusable, StochRsiResult>
{
    private protected override StreamHub<IReusable, StochRsiResult> Subscribe(BarHub barHub) => barHub.ToStochRsiHub(14, 14, 3, 1);

    private protected override IReadOnlyList<StochRsiResult> Series(IReadOnlyList<Bar> bars) => bars.ToStochRsi(14, 14, 3, 1);

    private protected override Func<BarHub, StreamHub<IReusable, StochRsiResult>>[] Variants => [
        static b => b.ToStochRsiHub(15, 14, 3, 1),
        static b => b.ToStochRsiHub(14, 15, 3, 1),
        static b => b.ToStochRsiHub(14, 14, 4, 1),
        static b => b.ToStochRsiHub(14, 14, 3, 2)];

    // empty hub, one value, the RSI seed and the value after it, the first stochastic, the first signal
    private protected override int[] WarmupSplits => [0, 1, 14, 15, 28, 30];
}

[TestClass]
public class EpmaStateSnapshot : StateSnapshotCases<SlopeResult, EpmaResult>
{
    private protected override StreamHub<SlopeResult, EpmaResult> Subscribe(BarHub barHub) => barHub.ToEpmaHub(10);

    private protected override IReadOnlyList<EpmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToEpma(10);

    private protected override Func<BarHub, StreamHub<SlopeResult, EpmaResult>>[] Variants => [static b => b.ToEpmaHub(11)];

    // empty hub, one value, the last value before the first slope, the first, the first slide
    private protected override int[] WarmupSplits => [0, 1, 9, 10, 11];
}

[TestClass]
public class StcStateSnapshot : StateSnapshotCases<MacdResult, StcResult>
{
    private protected override StreamHub<MacdResult, StcResult> Subscribe(BarHub barHub) => barHub.ToStcHub(10, 23, 50);

    private protected override IReadOnlyList<StcResult> Series(IReadOnlyList<Bar> bars) => bars.ToStc(10, 23, 50);

    private protected override Func<BarHub, StreamHub<MacdResult, StcResult>>[] Variants => [
        static b => b.ToStcHub(11, 23, 50),
        static b => b.ToStcHub(10, 24, 50),
        static b => b.ToStcHub(10, 23, 51)];

    // the three newest raw %K values
    private protected override int BytesAfterMembers => 3 * sizeof(double);

    private protected override byte StateVersion => 2;

    // empty hub, one value, the slow EMA seed, the last value before the first cycle window, the first STC, the next
    private protected override int[] WarmupSplits => [0, 1, 50, 59, 60, 61];
}

[TestClass]
public class MaEnvelopesStateSnapshot : StateSnapshotCases<IReusable, MaEnvelopeResult>
{
    private protected override StreamHub<IReusable, MaEnvelopeResult> Subscribe(BarHub barHub) => barHub.ToMaEnvelopesHub(14, 2.5, MaType.SMA);

    private protected override IReadOnlyList<MaEnvelopeResult> Series(IReadOnlyList<Bar> bars) => bars.ToMaEnvelopes(14, 2.5, MaType.SMA);

    private protected override Func<BarHub, StreamHub<IReusable, MaEnvelopeResult>>[] Variants => [
        static b => b.ToMaEnvelopesHub(15, 2.5, MaType.SMA),
        static b => b.ToMaEnvelopesHub(14, 3, MaType.SMA),
        static b => b.ToMaEnvelopesHub(14, 2.5, MaType.EMA)];

    // empty hub, one value, the last value before the first centerline, the first, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];
}
