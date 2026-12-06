namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Hull Moving Average (HMA).
/// </summary>
public class HmaHub
    : ChainHub<IReusable, HmaResult>, IHma
{
    private readonly int halfPeriods;
    private readonly int sqrtPeriods;
    private readonly double divisorSqrt;

    internal HmaHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Hma.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        halfPeriods = lookbackPeriods / 2;
        sqrtPeriods = (int)Math.Sqrt(lookbackPeriods);
        divisorSqrt = (double)sqrtPeriods * (sqrtPeriods + 1) / 2d;

        Name = $"HMA({lookbackPeriods})";

        ValidateCacheSize(Hma.WarmupPeriod(lookbackPeriods, sqrtPeriods), Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (HmaResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double hma = double.NaN;

        if (i >= LookbackPeriods + sqrtPeriods - 2)
        {
            // WMA(sqrt(n)) of the synthetic values 2 * WMA(n/2) - WMA(n)
            hma = 0d;
            int start = i - sqrtPeriods + 1;

            for (int offset = 0; offset < sqrtPeriods; offset++)
            {
                double synthValue
                    = (Wma.Increment(ProviderCache, halfPeriods, start + offset) * 2d)
                    - Wma.Increment(ProviderCache, LookbackPeriods, start + offset);

                hma += synthValue * (offset + 1) / divisorSqrt;
            }
        }

        HmaResult r = new(
            Timestamp: item.Timestamp,
            Hma: hma.NaN2Null());

        return (r, i);
    }

    // reads only the caches, so the cache is the whole state
    /// <inheritdoc/>
    private protected override SnapshotStateKind SnapshotState => SnapshotStateKind.Derived;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"HMA({LookbackPeriods})");
}

public static partial class Hma
{
    /// <summary>
    /// Creates an HMA streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An HMA hub.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static HmaHub ToHmaHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
        => new(chainProvider, lookbackPeriods);
}
