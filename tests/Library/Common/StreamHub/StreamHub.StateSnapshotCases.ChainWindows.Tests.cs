// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class RollingMaxStateSnapshot : StateSnapshotCases<IReusable, MathResult>
{
    private protected override StreamHub<IReusable, MathResult> Subscribe(BarHub barHub) => barHub.RollingMax(14);

    private protected override IReadOnlyList<MathResult> Series(IReadOnlyList<Bar> bars) => bars.RollingMax(14);

    private protected override Func<BarHub, StreamHub<IReusable, MathResult>>[] Variants => [static b => b.RollingMax(15)];

    // empty hub, one value, the last value before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];
}

[TestClass]
public class RollingMinStateSnapshot : StateSnapshotCases<IReusable, MathResult>
{
    private protected override StreamHub<IReusable, MathResult> Subscribe(BarHub barHub) => barHub.RollingMin(14);

    private protected override IReadOnlyList<MathResult> Series(IReadOnlyList<Bar> bars) => bars.RollingMin(14);

    private protected override Func<BarHub, StreamHub<IReusable, MathResult>>[] Variants => [static b => b.RollingMin(15)];

    // empty hub, one value, the last value before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];
}

[TestClass]
public class RollingMedianStateSnapshot : StateSnapshotCases<IReusable, MathResult>
{
    private protected override StreamHub<IReusable, MathResult> Subscribe(BarHub barHub) => barHub.RollingMedian(14);

    private protected override IReadOnlyList<MathResult> Series(IReadOnlyList<Bar> bars) => bars.RollingMedian(14);

    private protected override Func<BarHub, StreamHub<IReusable, MathResult>>[] Variants => [static b => b.RollingMedian(15)];

    // empty hub, one value, the last value before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];
}

[TestClass]
public class RocStateSnapshot : StateSnapshotCases<IReusable, RocResult>
{
    private protected override StreamHub<IReusable, RocResult> Subscribe(BarHub barHub) => barHub.ToRocHub(14);

    private protected override IReadOnlyList<RocResult> Series(IReadOnlyList<Bar> bars) => bars.ToRoc(14);

    private protected override Func<BarHub, StreamHub<IReusable, RocResult>>[] Variants => [static b => b.ToRocHub(15)];

    // empty hub, one value, the last value before the first change, the first change, the next
    private protected override int[] WarmupSplits => [0, 1, 14, 15, 16];
}

[TestClass]
public class CmoStateSnapshot : StateSnapshotCases<IReusable, CmoResult>
{
    private protected override StreamHub<IReusable, CmoResult> Subscribe(BarHub barHub) => barHub.ToCmoHub(14);

    private protected override IReadOnlyList<CmoResult> Series(IReadOnlyList<Bar> bars) => bars.ToCmo(14);

    private protected override Func<BarHub, StreamHub<IReusable, CmoResult>>[] Variants => [static b => b.ToCmoHub(15)];

    // empty hub, the first change, the last change before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 14, 15, 16];
}

[TestClass]
public class DpoStateSnapshot : StateSnapshotCases<IReusable, DpoResult>
{
    private protected override StreamHub<IReusable, DpoResult> Subscribe(BarHub barHub) => barHub.ToDpoHub(14);

    private protected override IReadOnlyList<DpoResult> Series(IReadOnlyList<Bar> bars) => bars.ToDpo(14);

    private protected override Func<BarHub, StreamHub<IReusable, DpoResult>>[] Variants => [static b => b.ToDpoHub(15)];

    // empty hub, the offset, the first value it reaches back to, the first SMA, the first SMA the offset reaches
    private protected override int[] WarmupSplits => [0, 7, 8, 14, 22];
}

[TestClass]
public class HurstStateSnapshot : StateSnapshotCases<IReusable, HurstResult>
{
    private protected override StreamHub<IReusable, HurstResult> Subscribe(BarHub barHub) => barHub.ToHurstHub(20);

    private protected override IReadOnlyList<HurstResult> Series(IReadOnlyList<Bar> bars) => bars.ToHurst(20);

    private protected override Func<BarHub, StreamHub<IReusable, HurstResult>>[] Variants => [static b => b.ToHurstHub(21)];

    // empty hub, one value, the last value before the first full window of changes, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 20, 21, 22];
}

[TestClass]
public class SlopeStateSnapshot : StateSnapshotCases<IReusable, SlopeResult>
{
    private protected override StreamHub<IReusable, SlopeResult> Subscribe(BarHub barHub) => barHub.ToSlopeHub(14);

    private protected override IReadOnlyList<SlopeResult> Series(IReadOnlyList<Bar> bars) => bars.ToSlope(14);

    private protected override Func<BarHub, StreamHub<IReusable, SlopeResult>>[] Variants => [static b => b.ToSlopeHub(15)];

    // empty hub, one value, the last value before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];

    private protected override byte StateVersion => 2;
}

[TestClass]
public class SmaAnalysisStateSnapshot : StateSnapshotCases<IReusable, SmaAnalysisResult>
{
    private protected override StreamHub<IReusable, SmaAnalysisResult> Subscribe(BarHub barHub) => barHub.ToSmaAnalysisHub(14);

    private protected override IReadOnlyList<SmaAnalysisResult> Series(IReadOnlyList<Bar> bars) => bars.ToSmaAnalysis(14);

    private protected override Func<BarHub, StreamHub<IReusable, SmaAnalysisResult>>[] Variants => [static b => b.ToSmaAnalysisHub(15)];

    // empty hub, one value, the last value before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];
}

[TestClass]
public class StdDevStateSnapshot : StateSnapshotCases<IReusable, StdDevResult>
{
    private protected override StreamHub<IReusable, StdDevResult> Subscribe(BarHub barHub) => barHub.ToStdDevHub(14);

    private protected override IReadOnlyList<StdDevResult> Series(IReadOnlyList<Bar> bars) => bars.ToStdDev(14);

    private protected override Func<BarHub, StreamHub<IReusable, StdDevResult>>[] Variants => [static b => b.ToStdDevHub(15)];

    // empty hub, one value, the last value before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];

    private protected override byte StateVersion => 2;
}

[TestClass]
public class BollingerBandsStateSnapshot : StateSnapshotCases<IReusable, BollingerBandsResult>
{
    private protected override StreamHub<IReusable, BollingerBandsResult> Subscribe(BarHub barHub) => barHub.ToBollingerBandsHub(20, 2);

    private protected override IReadOnlyList<BollingerBandsResult> Series(IReadOnlyList<Bar> bars) => bars.ToBollingerBands(20, 2);

    private protected override Func<BarHub, StreamHub<IReusable, BollingerBandsResult>>[] Variants => [
        static b => b.ToBollingerBandsHub(21, 2),
        static b => b.ToBollingerBandsHub(20, 2.5)];

    // empty hub, one value, the last value before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 19, 20, 21];

    private protected override byte StateVersion => 2;
}

[TestClass]
public class UlcerIndexStateSnapshot : StateSnapshotCases<IReusable, UlcerIndexResult>
{
    private protected override StreamHub<IReusable, UlcerIndexResult> Subscribe(BarHub barHub) => barHub.ToUlcerIndexHub(14);

    private protected override IReadOnlyList<UlcerIndexResult> Series(IReadOnlyList<Bar> bars) => bars.ToUlcerIndex(14);

    private protected override Func<BarHub, StreamHub<IReusable, UlcerIndexResult>>[] Variants => [static b => b.ToUlcerIndexHub(15)];

    // empty hub, one value, the first full window, its first slide, the first full window of drawdowns, its first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 27, 28];
}

[TestClass]
public class AwesomeStateSnapshot : StateSnapshotCases<IReusable, AwesomeResult>
{
    private protected override StreamHub<IReusable, AwesomeResult> Subscribe(BarHub barHub) => barHub.ToAwesomeHub(5, 34);

    private protected override IReadOnlyList<AwesomeResult> Series(IReadOnlyList<Bar> bars) => bars.ToAwesome(5, 34);

    private protected override Func<BarHub, StreamHub<IReusable, AwesomeResult>>[] Variants => [
        static b => b.ToAwesomeHub(6, 34),
        static b => b.ToAwesomeHub(5, 35)];

    // empty hub, the fast window filling and full, the slow window filling and full, the first slide
    private protected override int[] WarmupSplits => [0, 4, 5, 33, 34, 35];
}

[TestClass]
public class ScalarMathStateSnapshot : StateSnapshotCases<IReusable, MathResult>
{
    private protected override StreamHub<IReusable, MathResult> Subscribe(BarHub barHub) => barHub.PlusPercent(-2.5);

    private protected override IReadOnlyList<MathResult> Series(IReadOnlyList<Bar> bars) => bars.PlusPercent(-2.5);

    private protected override Func<BarHub, StreamHub<IReusable, MathResult>>[] Variants => [
        static b => b.Plus(-2.5),
        static b => b.PlusPercent(-3)];

    // empty hub, then each value stands alone
    private protected override int[] WarmupSplits => [0, 1, 2];

    private protected override string[] NonIdentityParameters => ["paramName"];
}
