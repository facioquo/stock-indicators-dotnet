namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for McGinley Dynamic.
/// </summary>
public class DynamicHub
    : ChainHub<IReusable, DynamicResult>, IDynamic
{
    internal DynamicHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods,
        double kFactor = 0.6) : base(provider)
    {
        MgDynamic.Validate(lookbackPeriods, kFactor);
        LookbackPeriods = lookbackPeriods;
        KFactor = kFactor;
        Name = $"DYNAMIC({lookbackPeriods},{kFactor})";

        ValidateCacheSize(lookbackPeriods, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double KFactor { get; }

    /// <inheritdoc/>
    protected override (DynamicResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double dyn = i == 0
            ? double.NaN
            : MgDynamic.Increment(
                LookbackPeriods,
                KFactor,
                newVal: item.Value,
                prevDyn: Cache[i - 1].Dynamic ?? ProviderCache[i - 1].Value);

        DynamicResult r = new(
            Timestamp: item.Timestamp,
            Dynamic: dyn.NaN2Null());

        return (r, i);
    }

    // reads only the caches, so the cache is the whole state
    /// <inheritdoc/>
    private protected override SnapshotStateKind SnapshotState => SnapshotStateKind.Derived;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"DYNAMIC({LookbackPeriods},{KFactor})");
}

public static partial class MgDynamic
{
    /// <summary>
    /// Creates a Dynamic streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="kFactor">Smoothing factor for the calculation.</param>
    /// <returns>A Dynamic hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods or kFactor are invalid.</exception>
    public static DynamicHub ToDynamicHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods,
        double kFactor = 0.6)
             => new(chainProvider, lookbackPeriods, kFactor);
}
