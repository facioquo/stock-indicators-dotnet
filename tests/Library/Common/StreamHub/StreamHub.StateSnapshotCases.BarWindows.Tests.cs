// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class BarPartStateSnapshot : StateSnapshotCases<IBar, TimeValue>
{
    private protected override StreamHub<IBar, TimeValue> Subscribe(BarHub barHub) => barHub.ToBarPartHub(CandlePart.HL2);

    private protected override IReadOnlyList<TimeValue> Series(IReadOnlyList<Bar> bars) => bars.ToBarPart(CandlePart.HL2);

    private protected override Func<BarHub, StreamHub<IBar, TimeValue>>[] Variants => [static b => b.ToBarPartHub(CandlePart.OHLC4)];

    // empty hub, then each bar stands alone
    private protected override int[] WarmupSplits => [0, 1, 2];
}

[TestClass]
public class HeikinAshiStateSnapshot : StateSnapshotCases<IBar, HeikinAshiResult>
{
    private protected override StreamHub<IBar, HeikinAshiResult> Subscribe(BarHub barHub) => barHub.ToHeikinAshiHub();

    private protected override IReadOnlyList<HeikinAshiResult> Series(IReadOnlyList<Bar> bars) => bars.ToHeikinAshi();

    private protected override Func<BarHub, StreamHub<IBar, HeikinAshiResult>>[] Variants => [];

    // empty hub, the first bar, the first bar that reads the one before it
    private protected override int[] WarmupSplits => [0, 1, 2];
}

[TestClass]
public class TrStateSnapshot : StateSnapshotCases<IBar, TrResult>
{
    private protected override StreamHub<IBar, TrResult> Subscribe(BarHub barHub) => barHub.ToTrHub();

    private protected override IReadOnlyList<TrResult> Series(IReadOnlyList<Bar> bars) => bars.ToTr();

    private protected override Func<BarHub, StreamHub<IBar, TrResult>>[] Variants => [];

    // empty hub, the first bar, the first bar with a prior close
    private protected override int[] WarmupSplits => [0, 1, 2];
}

[TestClass]
public class DojiStateSnapshot : StateSnapshotCases<IBar, CandleResult>
{
    private protected override StreamHub<IBar, CandleResult> Subscribe(BarHub barHub) => barHub.ToDojiHub(0.1);

    private protected override IReadOnlyList<CandleResult> Series(IReadOnlyList<Bar> bars) => bars.ToDoji(0.1);

    private protected override Func<BarHub, StreamHub<IBar, CandleResult>>[] Variants => [static b => b.ToDojiHub(0.2)];

    // empty hub, then each bar stands alone
    private protected override int[] WarmupSplits => [0, 1, 2];
}

[TestClass]
public class MarubozuStateSnapshot : StateSnapshotCases<IBar, CandleResult>
{
    private protected override StreamHub<IBar, CandleResult> Subscribe(BarHub barHub) => barHub.ToMarubozuHub(95);

    private protected override IReadOnlyList<CandleResult> Series(IReadOnlyList<Bar> bars) => bars.ToMarubozu(95);

    private protected override Func<BarHub, StreamHub<IBar, CandleResult>>[] Variants => [static b => b.ToMarubozuHub(90)];

    // empty hub, then each bar stands alone
    private protected override int[] WarmupSplits => [0, 1, 2];
}

[TestClass]
public class BopStateSnapshot : StateSnapshotCases<IBar, BopResult>
{
    private protected override StreamHub<IBar, BopResult> Subscribe(BarHub barHub) => barHub.ToBopHub(14);

    private protected override IReadOnlyList<BopResult> Series(IReadOnlyList<Bar> bars) => bars.ToBop(14);

    private protected override Func<BarHub, StreamHub<IBar, BopResult>>[] Variants => [static b => b.ToBopHub(15)];

    // empty hub, one bar, the last bar before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];
}

[TestClass]
public class AroonStateSnapshot : StateSnapshotCases<IBar, AroonResult>
{
    private protected override StreamHub<IBar, AroonResult> Subscribe(BarHub barHub) => barHub.ToAroonHub(25);

    private protected override IReadOnlyList<AroonResult> Series(IReadOnlyList<Bar> bars) => bars.ToAroon(25);

    private protected override Func<BarHub, StreamHub<IBar, AroonResult>>[] Variants => [static b => b.ToAroonHub(26)];

    // empty hub, one bar, the last bar before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 25, 26, 27];
}

[TestClass]
public class CciStateSnapshot : StateSnapshotCases<IBar, CciResult>
{
    private protected override StreamHub<IBar, CciResult> Subscribe(BarHub barHub) => barHub.ToCciHub(20);

    private protected override IReadOnlyList<CciResult> Series(IReadOnlyList<Bar> bars) => bars.ToCci(20);

    private protected override Func<BarHub, StreamHub<IBar, CciResult>>[] Variants => [static b => b.ToCciHub(21)];

    // empty hub, one bar, the last bar before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 19, 20, 21];

    private protected override byte StateVersion => 3;
}

[TestClass]
public class ChopStateSnapshot : StateSnapshotCases<IBar, ChopResult>
{
    private protected override StreamHub<IBar, ChopResult> Subscribe(BarHub barHub) => barHub.ToChopHub(14);

    private protected override IReadOnlyList<ChopResult> Series(IReadOnlyList<Bar> bars) => bars.ToChop(14);

    private protected override Func<BarHub, StreamHub<IBar, ChopResult>>[] Variants => [static b => b.ToChopHub(15)];

    // empty hub, the first bar, the last bar before the first full window of true ranges, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 14, 15, 16];
}

[TestClass]
public class CmfStateSnapshot : StateSnapshotCases<IBar, CmfResult>
{
    private protected override StreamHub<IBar, CmfResult> Subscribe(BarHub barHub) => barHub.ToCmfHub(20);

    private protected override IReadOnlyList<CmfResult> Series(IReadOnlyList<Bar> bars) => bars.ToCmf(20);

    private protected override Func<BarHub, StreamHub<IBar, CmfResult>>[] Variants => [static b => b.ToCmfHub(21)];

    // empty hub, one bar, the last bar before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 19, 20, 21];
}

[TestClass]
public class DonchianStateSnapshot : StateSnapshotCases<IBar, DonchianResult>
{
    private protected override StreamHub<IBar, DonchianResult> Subscribe(BarHub barHub) => barHub.ToDonchianHub(20);

    private protected override IReadOnlyList<DonchianResult> Series(IReadOnlyList<Bar> bars) => bars.ToDonchian(20);

    private protected override Func<BarHub, StreamHub<IBar, DonchianResult>>[] Variants => [static b => b.ToDonchianHub(21)];

    // empty hub, one bar, the last bar before the first window behind the current bar, the first, the first slide
    private protected override int[] WarmupSplits => [0, 1, 20, 21, 22];
}

[TestClass]
public class FcbStateSnapshot : StateSnapshotCases<IBar, FcbResult>
{
    private protected override StreamHub<IBar, FcbResult> Subscribe(BarHub barHub) => barHub.ToFcbHub(2);

    private protected override IReadOnlyList<FcbResult> Series(IReadOnlyList<Bar> bars) => bars.ToFcb(2);

    private protected override Func<BarHub, StreamHub<IBar, FcbResult>>[] Variants => [static b => b.ToFcbHub(3)];

    // empty hub, one bar, the bar before the first fractal is confirmed, the first confirmation, a later one
    private protected override int[] WarmupSplits => [0, 1, 5, 6, 12];
}

[TestClass]
public class FractalStateSnapshot : StateSnapshotCases<IBar, FractalResult>
{
    private protected override StreamHub<IBar, FractalResult> Subscribe(BarHub barHub) => barHub.ToFractalHub(2, EndType.HighLow);

    private protected override IReadOnlyList<FractalResult> Series(IReadOnlyList<Bar> bars) => bars.ToFractal(2, EndType.HighLow);

    private protected override Func<BarHub, StreamHub<IBar, FractalResult>>[] Variants => [
        static b => new FractalHub(b, 3, 2, EndType.HighLow),
        static b => new FractalHub(b, 2, 3, EndType.HighLow),
        static b => b.ToFractalHub(2, EndType.Close)];

    // empty hub, one bar, the first bar with a left span, the last bar before the first confirmation, the first
    private protected override int[] WarmupSplits => [0, 1, 2, 4, 5];
}

[TestClass]
public class IchimokuStateSnapshot : StateSnapshotCases<IBar, IchimokuResult>
{
    private protected override StreamHub<IBar, IchimokuResult> Subscribe(BarHub barHub) => barHub.ToIchimokuHub(9, 26, 52);

    private protected override IReadOnlyList<IchimokuResult> Series(IReadOnlyList<Bar> bars) => bars.ToIchimoku(9, 26, 52);

    private protected override Func<BarHub, StreamHub<IBar, IchimokuResult>>[] Variants => [
        static b => b.ToIchimokuHub(10, 26, 52),
        static b => b.ToIchimokuHub(9, 27, 52),
        static b => b.ToIchimokuHub(9, 26, 53),
        static b => new IchimokuHub(b, 9, 26, 52, 27, 26),
        static b => new IchimokuHub(b, 9, 26, 52, 26, 27)];

    // empty hub, one bar, the first Tenkan, the first Kijun, the first Senkou B window, the first Senkou B it projects
    private protected override int[] WarmupSplits => [0, 1, 9, 26, 52, 78];
}

[TestClass]
public class MfiStateSnapshot : StateSnapshotCases<IBar, MfiResult>
{
    private protected override StreamHub<IBar, MfiResult> Subscribe(BarHub barHub) => barHub.ToMfiHub(14);

    private protected override IReadOnlyList<MfiResult> Series(IReadOnlyList<Bar> bars) => bars.ToMfi(14);

    private protected override Func<BarHub, StreamHub<IBar, MfiResult>>[] Variants => [static b => b.ToMfiHub(15)];

    private protected override byte StateVersion => 2;

    // empty hub, the first bar, the last bar before the first full window of flows, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 14, 15, 16];
}

[TestClass]
public class PivotsStateSnapshot : StateSnapshotCases<IBar, PivotsResult>
{
    private protected override StreamHub<IBar, PivotsResult> Subscribe(BarHub barHub) => barHub.ToPivotsHub(2, 2, 20, EndType.HighLow);

    private protected override IReadOnlyList<PivotsResult> Series(IReadOnlyList<Bar> bars) => bars.ToPivots(2, 2, 20, EndType.HighLow);

    private protected override Func<BarHub, StreamHub<IBar, PivotsResult>>[] Variants => [
        static b => b.ToPivotsHub(3, 2, 20, EndType.HighLow),
        static b => b.ToPivotsHub(2, 3, 20, EndType.HighLow),
        static b => b.ToPivotsHub(2, 2, 21, EndType.HighLow),
        static b => b.ToPivotsHub(2, 2, 20, EndType.Close)];

    // empty hub, one bar, the last bar before the first confirmation, the first, a trend line past the first
    private protected override int[] WarmupSplits => [0, 1, 4, 5, 30];
}

[TestClass]
public class RollingPivotsStateSnapshot : StateSnapshotCases<IBar, RollingPivotsResult>
{
    private protected override StreamHub<IBar, RollingPivotsResult> Subscribe(BarHub barHub) => barHub.ToRollingPivotsHub(20, 0, PivotPointType.Standard);

    private protected override IReadOnlyList<RollingPivotsResult> Series(IReadOnlyList<Bar> bars) => bars.ToRollingPivots(20, 0, PivotPointType.Standard);

    private protected override Func<BarHub, StreamHub<IBar, RollingPivotsResult>>[] Variants => [
        static b => b.ToRollingPivotsHub(21, 0, PivotPointType.Standard),
        static b => b.ToRollingPivotsHub(20, 1, PivotPointType.Standard),
        static b => b.ToRollingPivotsHub(20, 0, PivotPointType.Camarilla)];

    // empty hub, one bar, the last bar before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 19, 20, 21];
}

[TestClass]
public class UltimateStateSnapshot : StateSnapshotCases<IBar, UltimateResult>
{
    private protected override StreamHub<IBar, UltimateResult> Subscribe(BarHub barHub) => barHub.ToUltimateHub(7, 14, 28);

    private protected override IReadOnlyList<UltimateResult> Series(IReadOnlyList<Bar> bars) => bars.ToUltimate(7, 14, 28);

    private protected override Func<BarHub, StreamHub<IBar, UltimateResult>>[] Variants => [
        static b => b.ToUltimateHub(8, 14, 28),
        static b => b.ToUltimateHub(7, 15, 28),
        static b => b.ToUltimateHub(7, 14, 29)];

    // empty hub, the first bar, the last bar before the long window fills, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 28, 29, 30];
}

[TestClass]
public class VortexStateSnapshot : StateSnapshotCases<IBar, VortexResult>
{
    private protected override StreamHub<IBar, VortexResult> Subscribe(BarHub barHub) => barHub.ToVortexHub(14);

    private protected override IReadOnlyList<VortexResult> Series(IReadOnlyList<Bar> bars) => bars.ToVortex(14);

    private protected override Func<BarHub, StreamHub<IBar, VortexResult>>[] Variants => [static b => b.ToVortexHub(15)];

    // empty hub, the first bar, the last bar before the first full window of movements, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 14, 15, 16];
}

[TestClass]
public class WilliamsRStateSnapshot : StateSnapshotCases<IBar, WilliamsResult>
{
    private protected override StreamHub<IBar, WilliamsResult> Subscribe(BarHub barHub) => barHub.ToWilliamsRHub(14);

    private protected override IReadOnlyList<WilliamsResult> Series(IReadOnlyList<Bar> bars) => bars.ToWilliamsR(14);

    private protected override Func<BarHub, StreamHub<IBar, WilliamsResult>>[] Variants => [static b => b.ToWilliamsRHub(15)];

    // empty hub, one bar, the last bar before the first full window, the first full window, the first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];
}

[TestClass]
public class StochStateSnapshot : StateSnapshotCases<IBar, StochResult>
{
    private protected override StreamHub<IBar, StochResult> Subscribe(BarHub barHub) => barHub.ToStochHub(14, 3, 3);

    private protected override IReadOnlyList<StochResult> Series(IReadOnlyList<Bar> bars) => bars.ToStoch(14, 3, 3);

    private protected override Func<BarHub, StreamHub<IBar, StochResult>>[] Variants => [
        static b => b.ToStochHub(15, 3, 3),
        static b => b.ToStochHub(14, 4, 3),
        static b => b.ToStochHub(14, 3, 4),
        static b => b.ToStochHub(14, 3, 3, 4, 2, MaType.SMA),
        static b => b.ToStochHub(14, 3, 3, 3, 3, MaType.SMA),
        static b => b.ToStochHub(14, 3, 3, 3, 2, MaType.SMMA)];

    // empty hub, one bar, the first raw K, the first smoothed K, the first signal, its first slide
    private protected override int[] WarmupSplits => [0, 1, 13, 15, 17, 18];

    private protected override byte StateVersion => 2;
}
