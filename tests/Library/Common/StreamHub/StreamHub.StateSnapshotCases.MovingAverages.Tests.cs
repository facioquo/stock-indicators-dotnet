// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

// moving-average hubs whose state derives from their caches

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
