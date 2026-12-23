namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the T3 Moving Average indicator.
/// </summary>
public class T3Hub
    : ChainHub<IReusable, T3Result>, IT3
{
    private T3Result? prior;

    internal T3Hub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods,
        double volumeFactor) : base(provider)
    {
        T3.Validate(lookbackPeriods, volumeFactor);
        LookbackPeriods = lookbackPeriods;
        VolumeFactor = volumeFactor;
        K = 2d / (lookbackPeriods + 1);
        (C1, C2, C3, C4) = T3.Coefficients(volumeFactor);

        Name = $"T3({lookbackPeriods},{volumeFactor:F1})";

        // T3 requires 6 chained EMAs, each needing (N-1) periods to converge plus 100 extra.
        int requiredWarmup = (6 * (lookbackPeriods - 1)) + 100;
        ValidateCacheSize(requiredWarmup, Name);
        KeepPruneBoundary(1);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double VolumeFactor { get; }

    /// <inheritdoc/>
    public double K { get; }

    /// <inheritdoc/>
    public double C1 { get; }

    /// <inheritdoc/>
    public double C2 { get; }

    /// <inheritdoc/>
    public double C3 { get; }

    /// <inheritdoc/>
    public double C4 { get; }

    /// <inheritdoc/>
    protected override (T3Result result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        prior = this.Increment(item.Timestamp, item.Value, prior);
        return (prior, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
        => prior = HasResultAt(restoreIndex) ? ResultAt(restoreIndex) : null;

    // a rollback to the cache head reads the running EMAs from the kept pruned result
    /// <inheritdoc/>
    private protected override void WritePrunedResultState(BinaryWriter writer, T3Result result)
    {
        writer.Write(result.Ema1);
        writer.Write(result.Ema2);
        writer.Write(result.Ema3);
        writer.Write(result.Ema4);
        writer.Write(result.Ema5);
        writer.Write(result.Ema6);
    }

    /// <inheritdoc/>
    private protected override T3Result ReadPrunedResultState(BinaryReader reader, T3Result result)
        => result with {
            Ema1 = reader.ReadDouble(),
            Ema2 = reader.ReadDouble(),
            Ema3 = reader.ReadDouble(),
            Ema4 = reader.ReadDouble(),
            Ema5 = reader.ReadDouble(),
            Ema6 = reader.ReadDouble()
        };

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"T3({LookbackPeriods},{VolumeFactor})");
}

public static partial class T3
{
    /// <summary>
    /// Creates a T3 streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="volumeFactor">Volume factor for the calculation.</param>
    /// <returns>A T3 hub.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods or volume factor are invalid.</exception>
    public static T3Hub ToT3Hub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 5,
        double volumeFactor = 0.7)
        => new(chainProvider, lookbackPeriods, volumeFactor);
}
