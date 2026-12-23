namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Rate of Change with Bands (RocWb).
/// </summary>
public class RocWbHub
    : ChainHub<IReusable, RocWbResult>, IRocWb
{
    private readonly double k;
    private double prevEma = double.NaN;
    private readonly RollingWindow<double> rocSqBuffer;
    private readonly RollingWindow<double> rocEmaBuffer;

    // state after the provider items pruned so far; a rollback replays from it
    private double boundaryEma = double.NaN;
    private readonly RollingWindow<double> boundarySqBuffer;
    private readonly RollingWindow<double> boundaryEmaBuffer;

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
        rocSqBuffer = new RollingWindow<double>(stdDevPeriods);
        rocEmaBuffer = new RollingWindow<double>(emaPeriods);
        boundarySqBuffer = new RollingWindow<double>(stdDevPeriods);
        boundaryEmaBuffer = new RollingWindow<double>(emaPeriods);
        Name = $"ROCWB({lookbackPeriods},{emaPeriods},{stdDevPeriods})";

        // Validate cache size for warmup requirements
        // RocWb needs lookbackPeriods items for the first ROC value, then Max(emaPeriods, stdDevPeriods)
        // more items to fill the EMA/StdDev buffers — total item count, not a zero-based index.
        int requiredWarmup = lookbackPeriods + Math.Max(emaPeriods, stdDevPeriods);
        ValidateCacheSize(requiredWarmup, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public int EmaPeriods { get; }

    /// <inheritdoc/>
    public int StdDevPeriods { get; }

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
        // restore the state at the prune boundary
        prevEma = boundaryEma;
        rocSqBuffer.CopyFrom(boundarySqBuffer);
        rocEmaBuffer.CopyFrom(boundaryEmaBuffer);

        for (int p = 0; p <= restoreIndex; p++)
        {
            _ = RocWb.Increment(
                rocEmaBuffer, rocSqBuffer, ref prevEma, Roc(p), k, EmaPeriods, StdDevPeriods);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            _ = RocWb.Increment(
                boundaryEmaBuffer, boundarySqBuffer, ref boundaryEma, Roc(p), k, EmaPeriods, StdDevPeriods);
        }
    }

    /// <summary>
    /// Rate of change at a cache position, or NaN while incalculable.
    /// </summary>
    /// <param name="index">Position in the provider cache.</param>
    /// <returns>Rate of change, in percent.</returns>
    private double Roc(int index)
    {
        if (index + ProviderPrunedCount < LookbackPeriods)
        {
            return double.NaN;
        }

        double back = ProviderAt(index - LookbackPeriods).Value;

        return back != 0
            ? 100d * (ProviderAt(index).Value - back) / back
            : double.NaN;
    }

    // the EMA and windows at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
    {
        writer.Write(boundaryEma);
        SnapshotCodec.WriteWindow(writer, boundaryEmaBuffer);
        SnapshotCodec.WriteWindow(writer, boundarySqBuffer);
    }

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
    {
        double ema = reader.ReadDouble();
        double[] emaBuffer = SnapshotCodec.ReadWindow(reader, EmaPeriods);
        double[] sqBuffer = SnapshotCodec.ReadWindow(reader, StdDevPeriods);

        return () => {
            boundaryEma = ema;
            SnapshotCodec.LoadWindow(boundaryEmaBuffer, emaBuffer);
            SnapshotCodec.LoadWindow(boundarySqBuffer, sqBuffer);
        };
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ROCWB({LookbackPeriods},{EmaPeriods},{StdDevPeriods})");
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
