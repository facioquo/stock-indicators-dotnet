namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides streaming hub for calculating the Ulcer Index indicator.
/// </summary>
public class UlcerIndexHub
    : ChainHub<IReusable, UlcerIndexResult>, IUlcerIndex
{
    internal UlcerIndexHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        UlcerIndex.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"ULCER({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }
    /// <inheritdoc/>
    protected override (UlcerIndexResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        UlcerIndexResult r = new(
            Timestamp: item.Timestamp,
            UlcerIndex: i >= LookbackPeriods - 1
                ? UlcerIndex.Increment(ProviderCache, i, LookbackPeriods).NaN2Null()
                : null);

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        // stateless: each result reads its window from the provider cache
    }
}

public static partial class UlcerIndex
{
    /// <summary>
    /// Creates an Ulcer Index streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An Ulcer Index hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static UlcerIndexHub ToUlcerIndexHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
             => new(chainProvider, lookbackPeriods);
}
