namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a Simple Moving Average (SMA) Analysis stream hub.
/// </summary>
public class SmaAnalysisHub
    : ChainHub<IReusable, SmaAnalysisResult>, ISma
{
    private readonly Queue<double> buffer;

    internal SmaAnalysisHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Sma.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        buffer = new Queue<double>(lookbackPeriods);
        Name = $"SMA-ANALYSIS({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (SmaAnalysisResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        buffer.Update(LookbackPeriods, item.Value);

        return (SmaAnalysis.Increment(item.Timestamp, buffer, LookbackPeriods), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        buffer.Clear();

        // the item at restoreIndex is kept, not replayed, so the refill includes it
        int startIdx = FirstProviderAt(restoreIndex + 1 - LookbackPeriods);

        for (int p = startIdx; p <= restoreIndex; p++)
        {
            buffer.Update(LookbackPeriods, ProviderAt(p).Value);
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"SMA-ANALYSIS({LookbackPeriods})");
}

/// <summary>
/// Provides methods for creating SMA Analysis hubs.
/// </summary>
public static partial class SmaAnalysis
{
    /// <summary>
    /// Converts the chain provider to an SMA Analysis hub.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An SMA Analysis hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static SmaAnalysisHub ToSmaAnalysisHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods)
             => new(chainProvider, lookbackPeriods);
}
