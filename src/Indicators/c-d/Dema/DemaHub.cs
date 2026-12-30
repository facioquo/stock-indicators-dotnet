namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Double Exponential Moving Average (DEMA).
/// </summary>
public class DemaHub
    : ChainHub<IReusable, DemaResult>, IDema
{
    private double lastEma1 = double.NaN;
    private double lastEma2 = double.NaN;

    internal DemaHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Dema.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        K = 2d / (lookbackPeriods + 1);
        Name = $"DEMA({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods * 2, Name);
        KeepPruneBoundary(Math.Max(1, lookbackPeriods - 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double K { get; }

    /// <inheritdoc/>
    protected override (DemaResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double dema = double.NaN;

        if (i + ProviderPrunedCount >= LookbackPeriods - 1)
        {
            // re/initialize as SMA after warmup or a NaN gap
            if (double.IsNaN(lastEma2))
            {
                lastEma1 = lastEma2 = Sma.Increment(ProviderHistory, LookbackPeriods, ProviderHistoryIndex(i));
            }
            else
            {
                lastEma1 = Ema.Increment(K, lastEma1, item.Value);
                lastEma2 = Ema.Increment(K, lastEma2, lastEma1);
            }

            dema = Dema.Calculate(lastEma1, lastEma2);
        }

        DemaResult r = new(
            Timestamp: item.Timestamp,
            Dema: dema.NaN2Null()) {
            Ema1 = lastEma1,
            Ema2 = lastEma2
        };

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        if (HasResultAt(restoreIndex))
        {
            DemaResult prior = ResultAt(restoreIndex);
            lastEma1 = prior.Ema1;
            lastEma2 = prior.Ema2;
        }
        else
        {
            lastEma1 = lastEma2 = double.NaN;
        }
    }

    // a rollback to the cache head reads the running EMAs from the kept pruned result
    /// <inheritdoc/>
    private protected override void WritePrunedResultState(BinaryWriter writer, DemaResult result)
    {
        writer.Write(result.Ema1);
        writer.Write(result.Ema2);
    }

    /// <inheritdoc/>
    private protected override DemaResult ReadPrunedResultState(BinaryReader reader, DemaResult result)
        => result with {
            Ema1 = reader.ReadDouble(),
            Ema2 = reader.ReadDouble()
        };

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"DEMA({LookbackPeriods})");
}

public static partial class Dema
{
    /// <summary>
    /// Creates a DEMA streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A DEMA hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static DemaHub ToDemaHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
        => new(chainProvider, lookbackPeriods);
}
