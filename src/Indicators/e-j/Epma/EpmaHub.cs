namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Endpoint Moving Average (EPMA)
/// </summary>
public class EpmaHub
    : ChainHub<SlopeResult, EpmaResult>, IEpma
{
    // provider items pruned so far, to keep X values at their absolute positions
    private int globalIndexOffset;
    private int lastCacheSize;

    internal EpmaHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods)
        : this(provider.ToSlopeHub(lookbackPeriods), lookbackPeriods)
        => OwnProvider();

    internal EpmaHub(
        SlopeHub slopeHub,
        int lookbackPeriods) : base(slopeHub)
    {
        Epma.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"EPMA({lookbackPeriods})";

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc/>
    public override void OnAdd(SlopeResult item, bool notify, int? indexHint)
    {
        base.OnAdd(item, notify, indexHint);
        lastCacheSize = Cache.Count;
    }

    /// <inheritdoc/>
    protected override (EpmaResult result, int index)
        ToIndicator(SlopeResult item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        // endpoint of the regression line, at the 1-based X value Slope uses
        double? epma = ((item.Slope * (globalIndexOffset + i + 1)) + item.Intercept).NaN2Null();

        EpmaResult r = new(
            Timestamp: item.Timestamp,
            Epma: epma);

        return (r, i);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Nothing to restore: each result reads only its own Slope result, and the
    /// prune offset must survive rollbacks.
    /// </remarks>
    protected override void RollbackState(int restoreIndex) { }

    /// <inheritdoc/>
    protected override void PruneState(DateTime toTimestamp)
    {
        globalIndexOffset += lastCacheSize - Cache.Count;
        lastCacheSize = Cache.Count;
    }
}

public static partial class Epma
{
    /// <summary>
    /// Converts the chain provider to an EPMA hub.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An EPMA hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static EpmaHub ToEpmaHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 10)
             => new(chainProvider, lookbackPeriods);
}
