namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Rate of Change (ROC).
/// </summary>
public class RocHub
    : ChainHub<IReusable, RocResult>, IRoc
{
    internal RocHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Roc.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"ROC({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (RocResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        RocResult r = Roc.Increment(
            item.Timestamp,
            item.Value,
            i + ProviderPrunedCount >= LookbackPeriods ? ProviderAt(i - LookbackPeriods).Value : double.NaN);

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ROC({LookbackPeriods})");
}

public static partial class Roc
{
    /// <summary>
    /// Creates an ROC streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An ROC hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static RocHub ToRocHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
             => new(chainProvider, lookbackPeriods);
}
