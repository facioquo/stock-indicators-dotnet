// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

[TestClass]
public class BarAggregatorStateSnapshot : StateSnapshotCases<IBar, IBar>
{
    private protected override StreamHub<IBar, IBar> Subscribe(BarHub barHub)
        => barHub.ToBarAggregatorHub(BarInterval.Week);

    private protected override IReadOnlyList<IBar> Series(IReadOnlyList<Bar> bars)
        => bars.Aggregate(BarInterval.Week);

    private protected override Func<BarHub, StreamHub<IBar, IBar>>[] Variants => [
        static b => b.ToBarAggregatorHub(TimeSpan.FromDays(14)),
        static b => b.ToBarAggregatorHub(BarInterval.Week, GapFillMode.ForwardFill)];

    // empty hub, one bar, the first bar of the second week
    private protected override int[] WarmupSplits => [0, 1, 5];
}
