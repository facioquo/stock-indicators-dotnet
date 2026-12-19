namespace Observables;

/// <summary>
/// A hub without a snapshot identity, as an app's own hub would be, for the tests of a chain that cannot be
/// captured. Every library hub has one.
/// </summary>
internal sealed class NoSnapshotHub : ChainHub<IReusable, TimeValue>
{
    internal NoSnapshotHub(IChainProvider<IReusable> provider, string name) : base(provider)
    {
        Name = name;
        Reinitialize();
    }

    protected override (TimeValue result, int index) ToIndicator(IReusable item, int? indexHint)
        => (new TimeValue(item.Timestamp, item.Value), indexHint ?? ProviderCache.IndexOf(item, true));
}
