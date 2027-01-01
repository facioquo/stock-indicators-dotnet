// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class AtrStateSnapshot : StateSnapshotCases<IBar, AtrResult>
{
    private protected override StreamHub<IBar, AtrResult> Subscribe(BarHub barHub) => barHub.ToAtrHub(14);

    private protected override IReadOnlyList<AtrResult> Series(IReadOnlyList<Bar> bars) => bars.ToAtr(14);

    private protected override Func<BarHub, StreamHub<IBar, AtrResult>>[] Variants => [static b => b.ToAtrHub(15)];

    // empty hub, the first bar, the last bar before the seed, the seed, the first smoothed ATR
    private protected override int[] WarmupSplits => [0, 1, 14, 15, 16];
}

[TestClass]
public class AdlStateSnapshot : StateSnapshotCases<IBar, AdlResult>
{
    private protected override StreamHub<IBar, AdlResult> Subscribe(BarHub barHub) => barHub.ToAdlHub();

    private protected override IReadOnlyList<AdlResult> Series(IReadOnlyList<Bar> bars) => bars.ToAdl();

    private protected override Func<BarHub, StreamHub<IBar, AdlResult>>[] Variants => [];

    // empty hub, the first bar, the first running total
    private protected override int[] WarmupSplits => [0, 1, 2];
}

[TestClass]
public class ObvStateSnapshot : StateSnapshotCases<IBar, ObvResult>
{
    private protected override StreamHub<IBar, ObvResult> Subscribe(BarHub barHub) => barHub.ToObvHub();

    private protected override IReadOnlyList<ObvResult> Series(IReadOnlyList<Bar> bars) => bars.ToObv();

    private protected override Func<BarHub, StreamHub<IBar, ObvResult>>[] Variants => [];

    // empty hub, the first bar, the first running total
    private protected override int[] WarmupSplits => [0, 1, 2];
}

[TestClass]
public class MacdStateSnapshot : StateSnapshotCases<IReusable, MacdResult>
{
    private protected override StreamHub<IReusable, MacdResult> Subscribe(BarHub barHub) => barHub.ToMacdHub(12, 26, 9);

    private protected override IReadOnlyList<MacdResult> Series(IReadOnlyList<Bar> bars) => bars.ToMacd(12, 26, 9);

    private protected override Func<BarHub, StreamHub<IReusable, MacdResult>>[] Variants => [
        static b => b.ToMacdHub(13, 26, 9),
        static b => b.ToMacdHub(12, 27, 9),
        static b => b.ToMacdHub(12, 26, 10)];

    // empty hub, one value, the fast seed, the slow seed, the signal seed, the first signal increment
    private protected override int[] WarmupSplits => [0, 1, 12, 26, 34, 35];
}

[TestClass]
public class ElderRayStateSnapshot : StateSnapshotCases<IBar, ElderRayResult>
{
    private protected override StreamHub<IBar, ElderRayResult> Subscribe(BarHub barHub) => barHub.ToElderRayHub(13);

    private protected override IReadOnlyList<ElderRayResult> Series(IReadOnlyList<Bar> bars) => bars.ToElderRay(13);

    private protected override Func<BarHub, StreamHub<IBar, ElderRayResult>>[] Variants => [static b => b.ToElderRayHub(14)];

    // empty hub, one bar, the last bar before the EMA seed, the seed, the first increment
    private protected override int[] WarmupSplits => [0, 1, 12, 13, 14];
}

[TestClass]
public class ForceIndexStateSnapshot : StateSnapshotCases<IBar, ForceIndexResult>
{
    private protected override StreamHub<IBar, ForceIndexResult> Subscribe(BarHub barHub) => barHub.ToForceIndexHub(13);

    private protected override IReadOnlyList<ForceIndexResult> Series(IReadOnlyList<Bar> bars) => bars.ToForceIndex(13);

    private protected override Func<BarHub, StreamHub<IBar, ForceIndexResult>>[] Variants => [static b => b.ToForceIndexHub(14)];

    // empty hub, the first bar, the last bar before the seed, the seed, the first increment
    private protected override int[] WarmupSplits => [0, 1, 13, 14, 15];
}

[TestClass]
public class ChaikinOscStateSnapshot : StateSnapshotCases<IBar, ChaikinOscResult>
{
    private protected override StreamHub<IBar, ChaikinOscResult> Subscribe(BarHub barHub) => barHub.ToChaikinOscHub(3, 10);

    private protected override IReadOnlyList<ChaikinOscResult> Series(IReadOnlyList<Bar> bars) => bars.ToChaikinOsc(3, 10);

    private protected override Func<BarHub, StreamHub<IBar, ChaikinOscResult>>[] Variants => [
        static b => b.ToChaikinOscHub(4, 10),
        static b => b.ToChaikinOscHub(3, 11)];

    // empty hub, one bar, the fast seed, the last bar before the slow seed, the slow seed, the first increment
    private protected override int[] WarmupSplits => [0, 1, 3, 9, 10, 11];
}

[TestClass]
public class AlligatorStateSnapshot : StateSnapshotCases<IReusable, AlligatorResult>
{
    private protected override StreamHub<IReusable, AlligatorResult> Subscribe(BarHub barHub) => barHub.ToAlligatorHub();

    private protected override IReadOnlyList<AlligatorResult> Series(IReadOnlyList<Bar> bars) => bars.ToAlligator();

    private protected override Func<BarHub, StreamHub<IReusable, AlligatorResult>>[] Variants => [
        static b => b.ToAlligatorHub(14, 8, 8, 5, 5, 3),
        static b => b.ToAlligatorHub(13, 9, 8, 5, 5, 3),
        static b => b.ToAlligatorHub(13, 8, 9, 5, 5, 3),
        static b => b.ToAlligatorHub(13, 8, 8, 6, 5, 3),
        static b => b.ToAlligatorHub(13, 8, 8, 5, 6, 3),
        static b => b.ToAlligatorHub(13, 8, 8, 5, 5, 4)];

    // empty hub, one value, the first lips and teeth, the jaw seed, the first jaw it projects, the next
    private protected override int[] WarmupSplits => [0, 1, 8, 13, 20, 21];
}

[TestClass]
public class GatorStateSnapshot : StateSnapshotCases<AlligatorResult, GatorResult>
{
    private protected override StreamHub<AlligatorResult, GatorResult> Subscribe(BarHub barHub) => barHub.ToGatorHub();

    private protected override IReadOnlyList<GatorResult> Series(IReadOnlyList<Bar> bars) => bars.ToGator();

    private protected override Func<BarHub, StreamHub<AlligatorResult, GatorResult>>[] Variants => [];

    // empty hub, one value, the jaw seed, the first full alligator, the first gator change, the next
    private protected override int[] WarmupSplits => [0, 1, 13, 20, 21, 22];

    private protected override byte StateVersion => 2;
}

[TestClass]
public class KeltnerStateSnapshot : StateSnapshotCases<IBar, KeltnerResult>
{
    private protected override StreamHub<IBar, KeltnerResult> Subscribe(BarHub barHub) => barHub.ToKeltnerHub(20, 2, 10);

    private protected override IReadOnlyList<KeltnerResult> Series(IReadOnlyList<Bar> bars) => bars.ToKeltner(20, 2, 10);

    private protected override Func<BarHub, StreamHub<IBar, KeltnerResult>>[] Variants => [
        static b => b.ToKeltnerHub(21, 2, 10),
        static b => b.ToKeltnerHub(20, 2.5, 10),
        static b => b.ToKeltnerHub(20, 2, 11)];

    // empty hub, one bar, the ATR seed, the last bar before the EMA seed, the first channel, the first increment
    private protected override int[] WarmupSplits => [0, 1, 11, 19, 20, 21];

    [TestMethod]
    public void Capture_Pruned_WritesTheAtrOfEachKeptPrunedResult()
    {
        BarHub barHub = new(150);
        KeltnerHub hub = barHub.ToKeltnerHub(20, 2, 10);
        barHub.Add(Bars.Take(200).ToList());

        NodeRecord record = barHub.CaptureSnapshot().Open().RecordFor(hub.SnapshotLineage);
        // 50 bars pruned, of which the hub keeps the newest 20 results
        BarHub unpruned = new();
        KeltnerHub full = unpruned.ToKeltnerHub(20, 2, 10);
        unpruned.Add(Bars.Take(200).ToList());
        KeltnerResult[] kept = [.. full.Results.Skip(30).Take(20)];

        kept.Should().OnlyContain(static r => r.Atr != null);

        record.State.Should().Equal(kept.SelectMany(static r => BitConverter.GetBytes(r.Atr ?? double.NaN)));
    }
}
