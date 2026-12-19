namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Triple Exponential Moving Average Oscillator (TRIX) calculations.
/// </summary>
public class TrixHub
    : ChainHub<IReusable, TrixResult>, ITrix
{
    private double lastEma1 = double.NaN;
    private double lastEma2 = double.NaN;
    private double lastEma3 = double.NaN;

    internal TrixHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Trix.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        K = 2d / (lookbackPeriods + 1);
        Name = $"TRIX({lookbackPeriods})";

        // Validate cache size for warmup requirements
        // TRIX uses 3 chained EMAs; each requires lookbackPeriods for proper seeding.
        ValidateCacheSize(lookbackPeriods * 3, Name);
        KeepPruneBoundary(Math.Max(1, lookbackPeriods - 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double K { get; }

    /// <inheritdoc/>
    protected override (TrixResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double? ema3 = null;
        double? trix = null;

        if (i + ProviderPrunedCount >= LookbackPeriods - 1)
        {
            // re/initialize as SMA after warmup or a NaN gap
            if (double.IsNaN(lastEma3))
            {
                lastEma1 = lastEma2 = lastEma3 = Sma.Increment(ProviderHistory, LookbackPeriods, ProviderHistoryIndex(i));
            }
            else
            {
                double prevEma3 = lastEma3;
                lastEma1 = Ema.Increment(K, lastEma1, item.Value);
                lastEma2 = Ema.Increment(K, lastEma2, lastEma1);
                lastEma3 = Ema.Increment(K, lastEma3, lastEma2);

                ema3 = lastEma3.NaN2Null();
                trix = (100 * (lastEma3 - prevEma3) / prevEma3).NaN2Null();
            }
        }

        TrixResult r = new(
            Timestamp: item.Timestamp,
            Ema3: ema3,
            Trix: trix) {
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
            // the seed row shows no Ema3, but all three EMAs equal the seed there
            TrixResult prior = ResultAt(restoreIndex);
            lastEma1 = prior.Ema1;
            lastEma2 = prior.Ema2;
            lastEma3 = prior.Ema3 ?? prior.Ema2;
        }
        else
        {
            lastEma1 = lastEma2 = lastEma3 = double.NaN;
        }
    }

    // a rollback to the cache head reads the running EMAs from the kept pruned result
    /// <inheritdoc/>
    private protected override void WritePrunedResultState(BinaryWriter writer, TrixResult result)
    {
        writer.Write(result.Ema1);
        writer.Write(result.Ema2);
    }

    /// <inheritdoc/>
    private protected override TrixResult ReadPrunedResultState(BinaryReader reader, TrixResult result)
        => result with {
            Ema1 = reader.ReadDouble(),
            Ema2 = reader.ReadDouble()
        };

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"TRIX({LookbackPeriods})");
}

public static partial class Trix
{
    /// <summary>
    /// Creates a TRIX streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A TRIX hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static TrixHub ToTrixHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
        => new(chainProvider, lookbackPeriods);
}
