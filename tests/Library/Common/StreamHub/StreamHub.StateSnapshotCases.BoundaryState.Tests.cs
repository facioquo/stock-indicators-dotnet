// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class AtrStopStateSnapshot : StateSnapshotCases<IBar, AtrStopResult>
{
    private protected override StreamHub<IBar, AtrStopResult> Subscribe(BarHub barHub) => barHub.ToAtrStopHub(21, 3, EndType.Close);

    private protected override IReadOnlyList<AtrStopResult> Series(IReadOnlyList<Bar> bars) => bars.ToAtrStop(21, 3, EndType.Close);

    private protected override Func<BarHub, StreamHub<IBar, AtrStopResult>>[] Variants => [
        static b => b.ToAtrStopHub(22, 3, EndType.Close),
        static b => b.ToAtrStopHub(21, 3.5, EndType.Close),
        static b => b.ToAtrStopHub(21, 3, EndType.HighLow)];

    // empty hub, the first bar, the last bar before the ATR seed, the first stop, the next
    private protected override int[] WarmupSplits => [0, 1, 21, 22, 23];

    private protected override string[] BoundaryMembers => [
        "_boundary._isBullish", "_boundary._upperBand", "_boundary._lowerBand"];
}

[TestClass]
public class ChandelierStateSnapshot : StateSnapshotCases<IBar, ChandelierResult>
{
    private protected override StreamHub<IBar, ChandelierResult> Subscribe(BarHub barHub) => barHub.ToChandelierHub(22, 3, Direction.Long);

    private protected override IReadOnlyList<ChandelierResult> Series(IReadOnlyList<Bar> bars) => bars.ToChandelier(22, 3, Direction.Long);

    private protected override Func<BarHub, StreamHub<IBar, ChandelierResult>>[] Variants => [
        static b => b.ToChandelierHub(23, 3, Direction.Long),
        static b => b.ToChandelierHub(22, 3.5, Direction.Long),
        static b => b.ToChandelierHub(22, 3, Direction.Short)];

    // empty hub, the first bar, the last bar before the ATR seed, the first exit, the next
    private protected override int[] WarmupSplits => [0, 1, 22, 23, 24];

    private protected override string[] BoundaryMembers => [
        "_boundaryAtr"];
}

[TestClass]
public class FisherTransformStateSnapshot : StateSnapshotCases<IReusable, FisherTransformResult>
{
    private protected override StreamHub<IReusable, FisherTransformResult> Subscribe(BarHub barHub) => barHub.ToFisherTransformHub(10);

    private protected override IReadOnlyList<FisherTransformResult> Series(IReadOnlyList<Bar> bars) => bars.ToFisherTransform(10);

    private protected override Func<BarHub, StreamHub<IReusable, FisherTransformResult>>[] Variants => [static b => b.ToFisherTransformHub(11)];

    // empty hub, the first value, the first that reads the one before it, the window filling and full, the first slide
    private protected override int[] WarmupSplits => [0, 1, 2, 9, 10, 11];

    private protected override string[] BoundaryMembers => [
        "_boundaryXv"];
}

[TestClass]
public class PivotPointsStateSnapshot : StateSnapshotCases<IBar, PivotPointsResult>
{
    private protected override StreamHub<IBar, PivotPointsResult> Subscribe(BarHub barHub) => barHub.ToPivotPointsHub(BarInterval.Week, PivotPointType.Standard);

    private protected override IReadOnlyList<PivotPointsResult> Series(IReadOnlyList<Bar> bars) => bars.ToPivotPoints(BarInterval.Week, PivotPointType.Standard);

    private protected override Func<BarHub, StreamHub<IBar, PivotPointsResult>>[] Variants => [
        static b => b.ToPivotPointsHub(BarInterval.Month, PivotPointType.Standard),
        static b => b.ToPivotPointsHub(BarInterval.Week, PivotPointType.Woodie)];

    // empty hub, the first bar, the bars around the first and second window changes
    private protected override int[] WarmupSplits => [0, 1, 5, 6, 11];

    private protected override string[] BoundaryMembers => [
        "_boundary._isStarted", "_boundary._windowId", "_boundary._windowHigh", "_boundary._windowLow", "_boundary._windowOpen", "_boundary._windowClose"];

    private protected override int BytesAfterMembers => 1 + (9 * sizeof(double));
}

[TestClass]
public class PmoStateSnapshot : StateSnapshotCases<IReusable, PmoResult>
{
    private protected override StreamHub<IReusable, PmoResult> Subscribe(BarHub barHub) => barHub.ToPmoHub(35, 20, 10);

    private protected override IReadOnlyList<PmoResult> Series(IReadOnlyList<Bar> bars) => bars.ToPmo(35, 20, 10);

    private protected override Func<BarHub, StreamHub<IReusable, PmoResult>>[] Variants => [
        static b => b.ToPmoHub(36, 20, 10),
        static b => b.ToPmoHub(35, 21, 10),
        static b => b.ToPmoHub(35, 20, 11)];

    // empty hub, the first value, the first ROC, the ROC EMA seed and next, the PMO seed and next
    private protected override int[] WarmupSplits => [0, 1, 2, 35, 36, 55, 56];

    private protected override string[] BoundaryMembers => [
        "_boundary._prevPrice", "_boundary._prevRocEma", "_boundary._prevPmo", "_boundary._prevSignal"];

    private protected override string CountMemberAfterState => "_boundary._rocs";

    [TestMethod]
    [DataRow(-1)]
    [DataRow(36)]
    public void Restore_WindowCountOutOfRange_Throws(int count)
    {
        BarHub barHub = new(150);
        PmoHub hub = barHub.ToPmoHub(35, 20, 10);
        barHub.Add(Bars.Take(200).ToList());
        ChainSnapshot snapshot = barHub.CaptureSnapshot().Open();
        NodeRecord record = snapshot.RecordFor(hub.SnapshotLineage);
        byte[] before = barHub.CaptureSnapshot();

        // four doubles precede the ROC window's count, which is full at 35
        const int countOffset = 4 * sizeof(double);
        byte[] state = [.. record.State];
        BitConverter.ToInt32(state, countOffset).Should().Be(35);
        BitConverter.GetBytes(count).CopyTo(state, countOffset);

        Action act = () => barHub.RestoreSnapshot(snapshot.WithRecord(hub.SnapshotLineage, (record with { State = state }).Write()));
        act.Should().ThrowExactly<InvalidDataException>();

        barHub.CaptureSnapshot().Should().Equal(before);
    }
}

[TestClass]
public class PvoStateSnapshot : StateSnapshotCases<IReusable, PvoResult>
{
    private protected override StreamHub<IReusable, PvoResult> Subscribe(BarHub barHub) => barHub.ToPvoHub(12, 26, 9);

    private protected override IReadOnlyList<PvoResult> Series(IReadOnlyList<Bar> bars) => bars.ToPvo(12, 26, 9);

    private protected override Func<BarHub, StreamHub<IReusable, PvoResult>>[] Variants => [
        static b => b.ToPvoHub(13, 26, 9),
        static b => b.ToPvoHub(12, 27, 9),
        static b => b.ToPvoHub(12, 26, 10)];

    // empty hub, one value, the fast seed, the slow seed, the signal seed, the first signal increment
    private protected override int[] WarmupSplits => [0, 1, 12, 26, 34, 35];

    private protected override string[] BoundaryMembers => [
        "_boundary._fastEma", "_boundary._slowEma", "_boundary._signal"];

    private protected override string CountMemberAfterState => "_boundary._fastValues";
}

[TestClass]
public class RocWbStateSnapshot : StateSnapshotCases<IReusable, RocWbResult>
{
    private protected override StreamHub<IReusable, RocWbResult> Subscribe(BarHub barHub) => barHub.ToRocWbHub(20, 5, 5);

    private protected override IReadOnlyList<RocWbResult> Series(IReadOnlyList<Bar> bars) => bars.ToRocWb(20, 5, 5);

    private protected override Func<BarHub, StreamHub<IReusable, RocWbResult>>[] Variants => [
        static b => b.ToRocWbHub(21, 5, 5),
        static b => b.ToRocWbHub(20, 6, 5),
        static b => b.ToRocWbHub(20, 5, 6)];

    // empty hub, one value, the last value before the first ROC, the first ROC, the EMA seed, the first band
    private protected override int[] WarmupSplits => [0, 1, 20, 21, 25, 26];

    private protected override string[] BoundaryMembers => [
        "boundaryEma"];

    private protected override string CountMemberAfterState => "boundaryEmaBuffer";
}

[TestClass]
public class SmiStateSnapshot : StateSnapshotCases<IBar, SmiResult>
{
    private protected override StreamHub<IBar, SmiResult> Subscribe(BarHub barHub) => barHub.ToSmiHub(13, 25, 2, 9);

    private protected override IReadOnlyList<SmiResult> Series(IReadOnlyList<Bar> bars) => bars.ToSmi(13, 25, 2, 9);

    private protected override Func<BarHub, StreamHub<IBar, SmiResult>>[] Variants => [
        static b => b.ToSmiHub(14, 25, 2, 9),
        static b => b.ToSmiHub(13, 26, 2, 9),
        static b => b.ToSmiHub(13, 25, 3, 9),
        static b => b.ToSmiHub(13, 25, 2, 10)];

    // empty hub, one bar, the last bar before the first window, the first SMI, the first smoothed one
    private protected override int[] WarmupSplits => [0, 1, 12, 13, 14];

    private protected override string[] BoundaryMembers => [
        "_boundary._lastSmEma1", "_boundary._lastSmEma2", "_boundary._lastHlEma1", "_boundary._lastHlEma2", "_boundary._lastSignal"];

    private protected override string CountMemberAfterState => "_boundary._window";
}

[TestClass]
public class StarcBandsStateSnapshot : StateSnapshotCases<IBar, StarcBandsResult>
{
    private protected override StreamHub<IBar, StarcBandsResult> Subscribe(BarHub barHub) => barHub.ToStarcBandsHub(5, 2, 10);

    private protected override IReadOnlyList<StarcBandsResult> Series(IReadOnlyList<Bar> bars) => bars.ToStarcBands(5, 2, 10);

    private protected override Func<BarHub, StreamHub<IBar, StarcBandsResult>>[] Variants => [
        static b => b.ToStarcBandsHub(6, 2, 10),
        static b => b.ToStarcBandsHub(5, 2.5, 10),
        static b => b.ToStarcBandsHub(5, 2, 11)];

    // empty hub, one bar, the first SMA, the last bar before the ATR seed, the first band, the next
    private protected override int[] WarmupSplits => [0, 1, 5, 10, 11, 12];

    private protected override string[] BoundaryMembers => [
        "_boundaryAtr"];
}

[TestClass]
public class TsiStateSnapshot : StateSnapshotCases<IReusable, TsiResult>
{
    private protected override StreamHub<IReusable, TsiResult> Subscribe(BarHub barHub) => barHub.ToTsiHub(25, 13, 7);

    private protected override IReadOnlyList<TsiResult> Series(IReadOnlyList<Bar> bars) => bars.ToTsi(25, 13, 7);

    private protected override Func<BarHub, StreamHub<IReusable, TsiResult>>[] Variants => [
        static b => b.ToTsiHub(26, 13, 7),
        static b => b.ToTsiHub(25, 14, 7),
        static b => b.ToTsiHub(25, 13, 8)];

    // empty hub, the first value, the first and second smoothing seeds and the bars after them, the signal seed
    private protected override int[] WarmupSplits => [0, 1, 25, 26, 37, 38, 44];

    private protected override string[] BoundaryMembers => [
        "_boundary._prevValue", "_boundary._cs1", "_boundary._as1", "_boundary._cs2", "_boundary._as2", "_boundary._signal"];

    private protected override string CountMemberAfterState => "_boundary._changes";
}

[TestClass]
public class VolatilityStopStateSnapshot : StateSnapshotCases<IBar, VolatilityStopResult>
{
    private protected override StreamHub<IBar, VolatilityStopResult> Subscribe(BarHub barHub) => barHub.ToVolatilityStopHub(7, 3);

    private protected override IReadOnlyList<VolatilityStopResult> Series(IReadOnlyList<Bar> bars) => bars.ToVolatilityStop(7, 3);

    private protected override Func<BarHub, StreamHub<IBar, VolatilityStopResult>>[] Variants => [
        static b => b.ToVolatilityStopHub(8, 3),
        static b => b.ToVolatilityStopHub(7, 3.5)];

    // empty hub, the first bar, the last bar before the seed, the seed, the first stop
    private protected override int[] WarmupSplits => [0, 1, 7, 8, 9];

    private protected override string[] BoundaryMembers => [
        "_boundaryAtr", "_boundary._sic", "_boundary._isLong", "_boundary.FirstStopFound"];

    private protected override string CountMemberAfterState => "_boundary._warmupCloses";
}

[TestClass]
public class ConnorsRsiStateSnapshot : StateSnapshotCases<IReusable, ConnorsRsiResult>
{
    private protected override StreamHub<IReusable, ConnorsRsiResult> Subscribe(BarHub barHub) => barHub.ToConnorsRsiHub(3, 2, 20);

    private protected override IReadOnlyList<ConnorsRsiResult> Series(IReadOnlyList<Bar> bars) => bars.ToConnorsRsi(3, 2, 20);

    private protected override Func<BarHub, StreamHub<IReusable, ConnorsRsiResult>>[] Variants => [
        static b => b.ToConnorsRsiHub(4, 2, 20),
        static b => b.ToConnorsRsiHub(3, 3, 20),
        static b => b.ToConnorsRsiHub(3, 2, 21)];

    // empty hub, the first value, the first streaks, the streak RSI seed, the first rank window, the first composite
    private protected override int[] WarmupSplits => [0, 1, 2, 3, 4, 21, 22];

    private protected override string[] BoundaryMembers => [
        "_boundary._streak", "_boundary._prevValue", "_boundary._avgGain", "_boundary._avgLoss"];

    private protected override string CountMemberAfterState => "_boundary._streaks";
}

[TestClass]
public class RenkoStateSnapshot : StateSnapshotCases<IBar, RenkoResult>
{
    private protected override StreamHub<IBar, RenkoResult> Subscribe(BarHub barHub) => barHub.ToRenkoHub(2.5m, EndType.Close);

    private protected override IReadOnlyList<RenkoResult> Series(IReadOnlyList<Bar> bars) => bars.ToRenko(2.5m, EndType.Close);

    private protected override Func<BarHub, StreamHub<IBar, RenkoResult>>[] Variants => [
        static b => b.ToRenkoHub(3m, EndType.Close),
        static b => b.ToRenkoHub(2.5m, EndType.HighLow)];

    // empty hub, the first bar, the bars before and around the first bricks
    private protected override int[] WarmupSplits => [0, 1, 2, 3, 10];

    private protected override string[] BoundaryMembers => [
        "_boundary._h", "_boundary._l", "_boundary._sumV"];

    private protected override int BytesAfterMembers => 1;
}

[TestClass]
public class MamaStateSnapshot : StateSnapshotCases<IReusable, MamaResult>
{
    private protected override StreamHub<IReusable, MamaResult> Subscribe(BarHub barHub) => barHub.ToMamaHub(0.5, 0.05);

    private protected override IReadOnlyList<MamaResult> Series(IReadOnlyList<Bar> bars) => bars.ToMama(0.5, 0.05);

    private protected override Func<BarHub, StreamHub<IReusable, MamaResult>>[] Variants => [
        static b => b.ToMamaHub(0.6, 0.05),
        static b => b.ToMamaHub(0.5, 0.06)];

    // empty hub, one value, the last value before the seed, the seed, the first adaptive step, the first full lookback
    private protected override int[] WarmupSplits => [0, 1, 5, 6, 7, 12];

    private protected override int BytesAfterMembers => sizeof(int);
}

[TestClass]
public class VwapStateSnapshot : StateSnapshotCases<IBar, VwapResult>
{
    private protected override StreamHub<IBar, VwapResult> Subscribe(BarHub barHub) => barHub.ToVwapHub();

    private protected override IReadOnlyList<VwapResult> Series(IReadOnlyList<Bar> bars) => bars.ToVwap();

    private protected override Func<BarHub, StreamHub<IBar, VwapResult>>[] Variants => [static b => b.ToVwapHub(Bars[10].Timestamp)];

    // empty hub, the anchor bar, the first running total
    private protected override int[] WarmupSplits => [0, 1, 2];

    private protected override string[] BoundaryMembers => [
        "_prunedVolume", "_prunedVolumeTp"];

    private protected override int BytesAfterMembers => 1 + sizeof(long);
}

[TestClass]
public class HammerStateSnapshot : StateSnapshotCases<IBar, CandleResult>
{
    private protected override StreamHub<IBar, CandleResult> Subscribe(BarHub barHub) => barHub.ToHammerHub(2, 10, 10);

    private protected override IReadOnlyList<CandleResult> Series(IReadOnlyList<Bar> bars) => bars.ToHammer(2, 10, 10);

    private protected override Func<BarHub, StreamHub<IBar, CandleResult>>[] Variants => [
        static b => b.ToHammerHub(3, 10, 10),
        static b => b.ToHammerHub(2, 15, 10),
        static b => b.ToHammerHub(2, 10, 11)];

    // empty hub, the first bar, the last bar before the trend seed, the seed, the first bar with a trend
    private protected override int[] WarmupSplits => [0, 1, 9, 10, 11];

    private protected override string[] BoundaryMembers => [
        "_boundary._trend"];

    private protected override string CountMemberAfterState => "_boundary._closes";
}

[TestClass]
public class InvertedHammerStateSnapshot : StateSnapshotCases<IBar, CandleResult>
{
    private protected override StreamHub<IBar, CandleResult> Subscribe(BarHub barHub) => barHub.ToInvertedHammerHub(2, 10, 10);

    private protected override IReadOnlyList<CandleResult> Series(IReadOnlyList<Bar> bars) => bars.ToInvertedHammer(2, 10, 10);

    private protected override Func<BarHub, StreamHub<IBar, CandleResult>>[] Variants => [
        static b => b.ToInvertedHammerHub(3, 10, 10),
        static b => b.ToInvertedHammerHub(2, 15, 10),
        static b => b.ToInvertedHammerHub(2, 10, 11)];

    // empty hub, the first bar, the last bar before the trend seed, the seed, the first bar with a trend
    private protected override int[] WarmupSplits => [0, 1, 9, 10, 11];

    private protected override string[] BoundaryMembers => [
        "_boundary._trend"];

    private protected override string CountMemberAfterState => "_boundary._closes";

    [TestMethod]
    public void SnapshotLineage_WithTheSameParameters_DiffersFromHammer()
    {
        BarHub barHub = new();

        barHub.ToInvertedHammerHub(2, 10, 10).SnapshotLineage
            .Should().NotBe(barHub.ToHammerHub(2, 10, 10).SnapshotLineage);
    }
}
