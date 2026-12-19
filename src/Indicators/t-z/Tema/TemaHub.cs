namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the Triple Exponential Moving Average (TEMA) indicator.
/// </summary>
public class TemaHub
    : ChainHub<IReusable, TemaResult>, ITema
{
    private double lastEma1 = double.NaN;
    private double lastEma2 = double.NaN;
    private double lastEma3 = double.NaN;

    internal TemaHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Tema.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        K = 2d / (lookbackPeriods + 1);
        Name = $"TEMA({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods * 3, Name);
        KeepPruneBoundary(Math.Max(1, lookbackPeriods - 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double K { get; }

    /// <inheritdoc/>
    protected override (TemaResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double tema = double.NaN;

        if (i + ProviderPrunedCount >= LookbackPeriods - 1)
        {
            // re/initialize as SMA after warmup or a NaN gap
            if (double.IsNaN(lastEma3))
            {
                lastEma1 = lastEma2 = lastEma3 = Sma.Increment(ProviderHistory, LookbackPeriods, ProviderHistoryIndex(i));
            }
            else
            {
                lastEma1 = Ema.Increment(K, lastEma1, item.Value);
                lastEma2 = Ema.Increment(K, lastEma2, lastEma1);
                lastEma3 = Ema.Increment(K, lastEma3, lastEma2);
            }

            tema = Tema.Calculate(lastEma1, lastEma2, lastEma3);
        }

        TemaResult r = new(
            Timestamp: item.Timestamp,
            Tema: tema.NaN2Null()) {
            Ema1 = lastEma1,
            Ema2 = lastEma2,
            Ema3 = lastEma3
        };

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        if (HasResultAt(restoreIndex))
        {
            TemaResult prior = ResultAt(restoreIndex);
            lastEma1 = prior.Ema1;
            lastEma2 = prior.Ema2;
            lastEma3 = prior.Ema3;
        }
        else
        {
            lastEma1 = lastEma2 = lastEma3 = double.NaN;
        }
    }

    // a rollback to the cache head reads the running EMAs from the kept pruned result
    /// <inheritdoc/>
    private protected override void WritePrunedResultState(BinaryWriter writer, TemaResult result)
    {
        writer.Write(result.Ema1);
        writer.Write(result.Ema2);
        writer.Write(result.Ema3);
    }

    /// <inheritdoc/>
    private protected override TemaResult ReadPrunedResultState(BinaryReader reader, TemaResult result)
        => result with {
            Ema1 = reader.ReadDouble(),
            Ema2 = reader.ReadDouble(),
            Ema3 = reader.ReadDouble()
        };

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"TEMA({LookbackPeriods})");
}

public static partial class Tema
{
    /// <summary>
    /// Creates a TEMA streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A TEMA hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static TemaHub ToTemaHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 20)
        => new(chainProvider, lookbackPeriods);
}
