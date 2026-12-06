namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the Hilbert Transform Instantaneous Trendline (HTL) indicator.
/// </summary>
public class HtTrendlineHub
    : ChainHub<IReusable, HtlResult>, IHtTrendline
{
    private readonly HtTrendlineState _state = new();

    internal HtTrendlineHub(
        IChainProvider<IReusable> provider) : base(provider)
    {
        Name = "HTL()";
        ValidateCacheSize(63, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    protected override (HtlResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (int dcPeriods, double trendline, double smoothPrice) = _state.Increment(item.Hl2OrValue());

        HtlResult result = new(
            Timestamp: item.Timestamp,
            DcPeriods: dcPeriods > 0 ? dcPeriods : null,
            Trendline: trendline.NaN2Null(),
            SmoothPrice: smoothPrice.NaN2Null());

        return (result, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        for (int p = 0; p <= restoreIndex; p++)
        {
            _ = _state.Increment(ProviderCache[p].Hl2OrValue());
        }
    }

    /// <inheritdoc/>
    protected override void PruneState(DateTime toTimestamp)
        => _state.KeepLast(Cache.Count);

    // RollbackState rebuilds the state from the caches, so a restore derives it the same way
    /// <inheritdoc/>
    private protected override SnapshotStateKind SnapshotState => SnapshotStateKind.Derived;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => "HTL()";
}

public static partial class HtTrendline
{
    /// <summary>
    /// Creates an HtTrendline streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <returns>An HtTrendline hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    public static HtTrendlineHub ToHtTrendlineHub(
        this IChainProvider<IReusable> chainProvider)
    {
        ArgumentNullException.ThrowIfNull(chainProvider);
        return new(chainProvider);
    }
}
