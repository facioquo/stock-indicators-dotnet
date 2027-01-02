// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class BetaStateSnapshot : StateSnapshotCases<PairedValue, BetaResult>
{
    private protected override StreamHub<PairedValue, BetaResult> Subscribe(BarHub barHub)
        => barHub.ToBetaHub(barHub.ToEmaHub(5), 20, BetaType.All);

    private protected override IReadOnlyList<BetaResult> Series(IReadOnlyList<Bar> bars)
        => bars.ToBeta(bars.ToEma(5), 20, BetaType.All);

    private protected override Func<BarHub, StreamHub<PairedValue, BetaResult>>[] Variants => [
        static b => b.ToBetaHub(b.ToEmaHub(5), 21, BetaType.All),
        static b => b.ToBetaHub(b.ToEmaHub(5), 20, BetaType.Standard)];

    // empty hub, one pair, the last pair before the first window, the first, the first slide
    private protected override int[] WarmupSplits => [0, 1, 19, 20, 21];

    private protected override byte StateVersion => 3;
}

[TestClass]
public class CorrelationStateSnapshot : StateSnapshotCases<PairedValue, CorrResult>
{
    private protected override StreamHub<PairedValue, CorrResult> Subscribe(BarHub barHub)
        => barHub.ToCorrelationHub(barHub.ToEmaHub(5), 20);

    private protected override IReadOnlyList<CorrResult> Series(IReadOnlyList<Bar> bars)
        => bars.ToCorrelation(bars.ToEma(5), 20);

    private protected override Func<BarHub, StreamHub<PairedValue, CorrResult>>[] Variants
        => [static b => b.ToCorrelationHub(b.ToEmaHub(5), 21)];

    // empty hub, one pair, the last pair before the first window, the first, the first slide
    private protected override int[] WarmupSplits => [0, 1, 18, 19, 20];

    private protected override byte StateVersion => 3;
}

[TestClass]
public class PrsStateSnapshot : StateSnapshotCases<PairedValue, PrsResult>
{
    private protected override StreamHub<PairedValue, PrsResult> Subscribe(BarHub barHub)
        => barHub.ToPrsHub(barHub.ToEmaHub(5), 20);

    private protected override IReadOnlyList<PrsResult> Series(IReadOnlyList<Bar> bars)
        => bars.ToPrs(bars.ToEma(5), 20);

    private protected override Func<BarHub, StreamHub<PairedValue, PrsResult>>[] Variants
        => [static b => b.ToPrsHub(b.ToEmaHub(5), 21)];

    // empty hub, one pair, the last pair before the first percent, the first, the next
    private protected override int[] WarmupSplits => [0, 1, 20, 21, 22];
}

[TestClass]
public class PairMathStateSnapshot : StateSnapshotCases<PairedValue, MathResult>
{
    private protected override StreamHub<PairedValue, MathResult> Subscribe(BarHub barHub)
        => barHub.Minus(barHub.ToSmaHub(5));

    private protected override IReadOnlyList<MathResult> Series(IReadOnlyList<Bar> bars)
        => bars.Minus(bars.ToSma(5));

    private protected override Func<BarHub, StreamHub<PairedValue, MathResult>>[] Variants
        => [static b => b.Plus(b.ToSmaHub(5))];

    // empty hub, one pair, the last pair before the first SMA, the first
    private protected override int[] WarmupSplits => [0, 1, 4, 5];
}
