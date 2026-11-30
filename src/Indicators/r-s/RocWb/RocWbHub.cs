namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Rate of Change with Bands (RocWb).
/// </summary>
public class RocWbHub
    : ChainHub<IReusable, RocWbResult>, IRocWb
{
    private readonly double k;
    private double prevEma = double.NaN;
    private readonly Queue<double> rocSqBuffer;
    private readonly Queue<double> rocEmaBuffer;

    internal RocWbHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods,
        int emaPeriods,
        int stdDevPeriods) : base(provider)
    {
        RocWb.Validate(lookbackPeriods, emaPeriods, stdDevPeriods);
        LookbackPeriods = lookbackPeriods;
        EmaPeriods = emaPeriods;
        StdDevPeriods = stdDevPeriods;
        k = 2d / (emaPeriods + 1);
        rocSqBuffer = new Queue<double>(stdDevPeriods);
        rocEmaBuffer = new Queue<double>(emaPeriods);
        Name = $"ROCWB({lookbackPeriods},{emaPeriods},{stdDevPeriods})";

        // Validate cache size for warmup requirements
        // RocWb needs lookbackPeriods items for the first ROC value, then Max(emaPeriods, stdDevPeriods)
        // more items to fill the EMA/StdDev buffers — total item count, not a zero-based index.
        int requiredWarmup = lookbackPeriods + Math.Max(emaPeriods, stdDevPeriods);
        ValidateCacheSize(requiredWarmup, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc/>
    public int EmaPeriods { get; init; }

    /// <inheritdoc/>
    public int StdDevPeriods { get; init; }
    /// <inheritdoc/>
    protected override (RocWbResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double roc = Roc(i);

        (double rocEma, double rocDev) = RocWb.Increment(
            rocEmaBuffer, rocSqBuffer, ref prevEma, roc, k, EmaPeriods, StdDevPeriods);

        // candidate result
        RocWbResult r = new(
            Timestamp: item.Timestamp,
            Roc: roc.NaN2Null(),
            RocEma: rocEma.NaN2Null(),
            UpperBand: rocDev.NaN2Null(),
            LowerBand: (-rocDev).NaN2Null());

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        // Clear state
        prevEma = double.NaN;
        rocSqBuffer.Clear();
        rocEmaBuffer.Clear();

        // Replay state up to restoreIndex
        for (int p = 0; p <= restoreIndex; p++)
        {
            _ = RocWb.Increment(
                rocEmaBuffer, rocSqBuffer, ref prevEma, Roc(p), k, EmaPeriods, StdDevPeriods);
        }
    }

    /// <summary>
    /// Rate of change at a cache position, or NaN while incalculable.
    /// </summary>
    /// <param name="index">Position in the provider cache.</param>
    /// <returns>Rate of change, in percent.</returns>
    private double Roc(int index)
    {
        if (index < LookbackPeriods)
        {
            return double.NaN;
        }

        double back = ProviderCache[index - LookbackPeriods].Value;

        return back != 0
            ? 100d * (ProviderCache[index].Value - back) / back
            : double.NaN;
    }
}

public static partial class RocWb
{
    /// <summary>
    /// Creates a RocWb streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window for ROC.</param>
    /// <param name="emaPeriods">Quantity of periods for EMA smoothing.</param>
    /// <param name="stdDevPeriods">Quantity of periods for standard deviation bands.</param>
    /// <returns>A RocWb hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the parameters are invalid.</exception>
    public static RocWbHub ToRocWbHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 20,
        int emaPeriods = 5,
        int stdDevPeriods = 5)
        => new(chainProvider, lookbackPeriods, emaPeriods, stdDevPeriods);
}
