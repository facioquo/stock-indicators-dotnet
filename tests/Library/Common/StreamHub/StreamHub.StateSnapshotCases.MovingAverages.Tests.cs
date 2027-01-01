// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

// moving-average hubs; DEMA, TEMA, TRIX and T3 also write the running EMAs of each kept pruned result

[TestClass]
public class AlmaStateSnapshot : StateSnapshotCases<IReusable, AlmaResult>
{
    private const int Lookback = 9;
    private const double Offset = 0.85;
    private const double Sigma = 6;

    private protected override StreamHub<IReusable, AlmaResult> Subscribe(BarHub barHub)
        => barHub.ToAlmaHub(Lookback, Offset, Sigma);

    private protected override IReadOnlyList<AlmaResult> Series(IReadOnlyList<Bar> bars)
        => bars.ToAlma(Lookback, Offset, Sigma);

    private protected override Func<BarHub, StreamHub<IReusable, AlmaResult>>[] Variants => [
        static b => b.ToAlmaHub(Lookback + 1, Offset, Sigma),
        static b => b.ToAlmaHub(Lookback, 0.9, Sigma),
        static b => b.ToAlmaHub(Lookback, Offset, 5)];

    // empty hub, one bar, the last bar before the window fills, the first window, the first slide
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class DynamicStateSnapshot : StateSnapshotCases<IReusable, DynamicResult>
{
    private const int Lookback = 14;
    private const double KFactor = 0.6;

    private protected override StreamHub<IReusable, DynamicResult> Subscribe(BarHub barHub)
        => barHub.ToDynamicHub(Lookback, KFactor);

    private protected override IReadOnlyList<DynamicResult> Series(IReadOnlyList<Bar> bars)
        => bars.ToDynamic(Lookback, KFactor);

    private protected override Func<BarHub, StreamHub<IReusable, DynamicResult>>[] Variants => [
        static b => b.ToDynamicHub(Lookback + 1, KFactor),
        static b => b.ToDynamicHub(Lookback, 0.7)];

    // empty hub, the seed bar, the first increments, around the lookback
    private protected override int[] WarmupSplits => [0, 1, 2, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class HmaStateSnapshot : StateSnapshotCases<IReusable, HmaResult>
{
    private const int Lookback = 16;

    private protected override StreamHub<IReusable, HmaResult> Subscribe(BarHub barHub) => barHub.ToHmaHub(Lookback);

    private protected override IReadOnlyList<HmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToHma(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, HmaResult>>[] Variants
        => [static b => b.ToHmaHub(Lookback + 1)];

    // empty hub, one bar, around the full WMA window, around the first HMA (the square-root window after it)
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 2, Lookback + 3, Lookback + 4];
}

[TestClass]
public class HtTrendlineStateSnapshot : StateSnapshotCases<IReusable, HtlResult>
{
    private protected override StreamHub<IReusable, HtlResult> Subscribe(BarHub barHub) => barHub.ToHtTrendlineHub();

    private protected override IReadOnlyList<HtlResult> Series(IReadOnlyList<Bar> bars) => bars.ToHtTrendline();

    // the hub has no parameters
    private protected override Func<BarHub, StreamHub<IReusable, HtlResult>>[] Variants => [];

    // empty hub, one bar, the first smoothed price, the first trendline, around the end of its warmup
    private protected override int[] WarmupSplits => [0, 1, 6, 7, 12, 13, 62, 63, 64];

    // the age of the oldest kept step, then the count of kept steps, which an unpruned hub writes as zeros
    private protected override int BytesAfterMembers => 2 * sizeof(int);

    private protected override byte StateVersion => 2;

    [TestMethod]
    public void Restore_AgeThatKeptStepsDoNotAllow_Throws()
    {
        // a hub drops steps only once it keeps all 50 its window reads back
        BarHub barHub = new();
        HtTrendlineHub hub = barHub.ToHtTrendlineHub();
        barHub.Add(Bars.Take(80).ToList());
        ChainSnapshot snapshot = barHub.CaptureSnapshot().Open();
        NodeRecord record = snapshot.RecordFor(hub.SnapshotLineage);

        record.State.Should().Equal(new byte[2 * sizeof(int)], "an unpruned hub keeps no steps");

        foreach ((int age, int kept) in new[] { (-1, 0), (1, 0), (0, 1), (2, 49) })
        {
            // twelve doubles a step
            byte[] bad = [
                .. BitConverter.GetBytes(age),
                .. BitConverter.GetBytes(kept),
                .. new byte[kept * 12 * sizeof(double)]];

            Action act = () => barHub.RestoreSnapshot(snapshot.WithRecord(hub.SnapshotLineage, (record with { State = bad }).Write()));
            act.Should().ThrowExactly<InvalidDataException>($"age {age}, {kept} kept");
            hub.Results.Should().HaveCount(80, "a rejected restore changes nothing");
        }
    }
}

[TestClass]
public class KamaStateSnapshot : StateSnapshotCases<IReusable, KamaResult>
{
    private const int ErPeriods = 10;
    private const int Fast = 2;
    private const int Slow = 30;

    private protected override StreamHub<IReusable, KamaResult> Subscribe(BarHub barHub)
        => barHub.ToKamaHub(ErPeriods, Fast, Slow);

    private protected override IReadOnlyList<KamaResult> Series(IReadOnlyList<Bar> bars)
        => bars.ToKama(ErPeriods, Fast, Slow);

    private protected override Func<BarHub, StreamHub<IReusable, KamaResult>>[] Variants => [
        static b => b.ToKamaHub(ErPeriods + 1, Fast, Slow),
        static b => b.ToKamaHub(ErPeriods, Fast + 1, Slow),
        static b => b.ToKamaHub(ErPeriods, Fast, Slow + 1)];

    // empty hub, one bar, around the first efficiency ratio and the seed
    private protected override int[] WarmupSplits => [0, 1, ErPeriods - 1, ErPeriods, ErPeriods + 1, ErPeriods + 2];

    private protected override byte StateVersion => 2;
}

[TestClass]
public class SmmaStateSnapshot : StateSnapshotCases<IReusable, SmmaResult>
{
    private const int Lookback = 14;

    private protected override StreamHub<IReusable, SmmaResult> Subscribe(BarHub barHub) => barHub.ToSmmaHub(Lookback);

    private protected override IReadOnlyList<SmmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToSmma(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, SmmaResult>>[] Variants
        => [static b => b.ToSmmaHub(Lookback + 1)];

    // empty hub, one bar, the last bar before the SMA seed, the seed, the first increment
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class VwmaStateSnapshot : StateSnapshotCases<IBar, VwmaResult>
{
    private const int Lookback = 10;

    private protected override StreamHub<IBar, VwmaResult> Subscribe(BarHub barHub) => barHub.ToVwmaHub(Lookback);

    private protected override IReadOnlyList<VwmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToVwma(Lookback);

    private protected override Func<BarHub, StreamHub<IBar, VwmaResult>>[] Variants
        => [static b => b.ToVwmaHub(Lookback + 1)];

    // empty hub, one bar, the last bar before the window fills, the first window, the first slide
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class WmaStateSnapshot : StateSnapshotCases<IReusable, WmaResult>
{
    private const int Lookback = 10;

    private protected override StreamHub<IReusable, WmaResult> Subscribe(BarHub barHub) => barHub.ToWmaHub(Lookback);

    private protected override IReadOnlyList<WmaResult> Series(IReadOnlyList<Bar> bars) => bars.ToWma(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, WmaResult>>[] Variants
        => [static b => b.ToWmaHub(Lookback + 1)];

    // empty hub, one bar, the last bar before the window fills, the first window, the first slide
    private protected override int[] WarmupSplits => [0, 1, Lookback - 1, Lookback, Lookback + 1];
}

[TestClass]
public class DemaStateSnapshot : StateSnapshotCases<IReusable, DemaResult>
{
    private const int Lookback = 14;

    private protected override StreamHub<IReusable, DemaResult> Subscribe(BarHub barHub) => barHub.ToDemaHub(Lookback);

    private protected override IReadOnlyList<DemaResult> Series(IReadOnlyList<Bar> bars) => bars.ToDema(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, DemaResult>>[] Variants
        => [static b => b.ToDemaHub(Lookback + 1)];

    // empty hub, one bar, the last bar before the SMA seed, the seed, the first increment
    private protected override int[] WarmupSplits => [0, 1, Lookback - 2, Lookback - 1, Lookback];

    [TestMethod]
    public void Capture_Pruned_WritesTheEmasOfEachKeptPrunedResult()
        => KeptPrunedEmas.Assert(static b => b.ToDemaHub(Lookback), Lookback - 1, static r => [r.Ema1, r.Ema2]);
}

[TestClass]
public class TemaStateSnapshot : StateSnapshotCases<IReusable, TemaResult>
{
    private const int Lookback = 20;

    private protected override StreamHub<IReusable, TemaResult> Subscribe(BarHub barHub) => barHub.ToTemaHub(Lookback);

    private protected override IReadOnlyList<TemaResult> Series(IReadOnlyList<Bar> bars) => bars.ToTema(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, TemaResult>>[] Variants
        => [static b => b.ToTemaHub(Lookback + 1)];

    // empty hub, one bar, the last bar before the SMA seed, the seed, the first increment
    private protected override int[] WarmupSplits => [0, 1, Lookback - 2, Lookback - 1, Lookback];

    [TestMethod]
    public void Capture_Pruned_WritesTheEmasOfEachKeptPrunedResult()
        => KeptPrunedEmas.Assert(static b => b.ToTemaHub(Lookback), Lookback - 1, static r => [r.Ema1, r.Ema2, r.Ema3]);
}

[TestClass]
public class TrixStateSnapshot : StateSnapshotCases<IReusable, TrixResult>
{
    private const int Lookback = 14;

    private protected override StreamHub<IReusable, TrixResult> Subscribe(BarHub barHub) => barHub.ToTrixHub(Lookback);

    private protected override IReadOnlyList<TrixResult> Series(IReadOnlyList<Bar> bars) => bars.ToTrix(Lookback);

    private protected override Func<BarHub, StreamHub<IReusable, TrixResult>>[] Variants
        => [static b => b.ToTrixHub(Lookback + 1)];

    // empty hub, one bar, the last bar before the SMA seed, the seed, the first TRIX, the next
    private protected override int[] WarmupSplits => [0, 1, Lookback - 2, Lookback - 1, Lookback, Lookback + 1];

    [TestMethod]
    public void Capture_Pruned_WritesTheEmasOfEachKeptPrunedResult()
        => KeptPrunedEmas.Assert(static b => b.ToTrixHub(Lookback), Lookback - 1, static r => [r.Ema1, r.Ema2]);
}

[TestClass]
public class T3StateSnapshot : StateSnapshotCases<IReusable, T3Result>
{
    private const int Lookback = 5;
    private const double VolumeFactor = 0.7;

    private protected override StreamHub<IReusable, T3Result> Subscribe(BarHub barHub)
        => barHub.ToT3Hub(Lookback, VolumeFactor);

    private protected override IReadOnlyList<T3Result> Series(IReadOnlyList<Bar> bars)
        => bars.ToT3(Lookback, VolumeFactor);

    private protected override Func<BarHub, StreamHub<IReusable, T3Result>>[] Variants => [
        static b => b.ToT3Hub(Lookback + 1, VolumeFactor),
        static b => b.ToT3Hub(Lookback, 0.74)];

    // empty hub, the seed bar, the first increments
    private protected override int[] WarmupSplits => [0, 1, 2];

    [TestMethod]
    public void Capture_Pruned_WritesTheEmasOfEachKeptPrunedResult()
        => KeptPrunedEmas.Assert(
            static b => b.ToT3Hub(Lookback, VolumeFactor), 1,
            static r => [r.Ema1, r.Ema2, r.Ema3, r.Ema4, r.Ema5, r.Ema6]);
}

/// <summary>
/// Checks that a hub writes the running EMAs its rollback reads from each kept pruned result,
/// which their JSON leaves out.
/// </summary>
internal static class KeptPrunedEmas
{
    private const int CacheSize = 150;
    private const int Total = 200;

    internal static void Assert<TResult>(
        Func<BarHub, StreamHub<IReusable, TResult>> subscribe, int kept, Func<TResult, double[]> emas)
        where TResult : IReusable
    {
        BarHub barHub = new(CacheSize);
        StreamHub<IReusable, TResult> hub = subscribe(barHub);
        barHub.Add(TestBase.Bars.Take(Total).ToList());

        NodeRecord record = barHub.CaptureSnapshot().Open().RecordFor(hub.SnapshotLineage);

        // the hub keeps the newest results of the bars pruned
        BarHub unpruned = new();
        StreamHub<IReusable, TResult> full = subscribe(unpruned);
        unpruned.Add(TestBase.Bars.Take(Total).ToList());
        TResult[] keptResults = [.. full.Results.Skip(Total - CacheSize - kept).Take(kept)];

        keptResults.Should().OnlyContain(r => !emas(r).Any(double.IsNaN));

        record.State.Should().Equal(keptResults.SelectMany(emas).SelectMany(BitConverter.GetBytes));
    }
}
