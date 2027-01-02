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

        // each step depends only on the steps before it, so truncating restores the state;
        // the state also holds the steps kept before the cache head
        => _state.KeepFirst(_state.Count - Cache.Count + restoreIndex + 1);

    // deepest step the state reads back: the 50-period dominant cycle window
    private const int PrunedStepsKept = 50;

    /// <inheritdoc/>
    protected override void PruneState(DateTime toTimestamp)
        // keep the steps a rollback to the head reads back through
        => _state.KeepLast(Cache.Count + PrunedStepsKept);

    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => _state.WriteFirst(writer, _state.Count - Cache.Count);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
        => _state.ReadFirst(reader, PrunedStepsKept);

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 3;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => "HTL";
}

public static partial class HtTrendline
{
    /// <summary>
    /// Creates an HtTrendline streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <returns>An HtTrendline hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static HtTrendlineHub ToHtTrendlineHub(
        this IChainProvider<IReusable> chainProvider)
    {
        ArgumentNullException.ThrowIfNull(chainProvider);
        return new(chainProvider);
    }
}
