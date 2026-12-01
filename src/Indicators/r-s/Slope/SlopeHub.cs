namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides streaming hub for Slope and linear regression calculations.
/// </summary>
/// <remarks>
/// The Slope indicator exhibits legitimate historical repaint behavior where Line values
/// for the last lookbackPeriods results are recalculated using the most recent slope/intercept.
/// This matches the Series implementation's behavior.
/// </remarks>
public class SlopeHub
    : ChainHub<IReusable, SlopeResult>, ISlope
{
    private readonly Queue<double> buffer;

    // Track how many items have been removed from the beginning (like BufferList)
    private int globalIndexOffset;

    // Track cache size to detect pruning
    private int lastCacheSize;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlopeHub"/> class.
    /// </summary>
    /// <param name="provider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentNullException">Thrown when the provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    internal SlopeHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Slope.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"SLOPE({lookbackPeriods})";
        buffer = new Queue<double>(lookbackPeriods);

        ValidateCacheSize(lookbackPeriods, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }
    /// <inheritdoc/>
    public override void OnAdd(IReusable item, bool notify, int? indexHint)
    {
        base.OnAdd(item, notify, indexHint);

        lastCacheSize = Cache.Count;

        // the line repaints over the window once the result is cached
        int currentIndex = Cache.Count - 1;
        if (currentIndex >= LookbackPeriods - 1)
        {
            UpdateLineValues(currentIndex);
        }
    }

    /// <inheritdoc/>
    protected override (SlopeResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        buffer.Update(LookbackPeriods, item.Value);

        if (i < LookbackPeriods - 1)
        {
            return (new SlopeResult(item.Timestamp), i);
        }

        (double slope, double intercept, double stdDev, double rSquared)
            = Slope.Increment(buffer, LookbackPeriods, globalIndexOffset + i);

        // the line is set in OnAdd, once this result is cached
        SlopeResult r = new(
            Timestamp: item.Timestamp,
            Slope: slope.NaN2Null(),
            Intercept: intercept.NaN2Null(),
            StdDev: stdDev.NaN2Null(),
            RSquared: rSquared.NaN2Null(),
            Line: null);

        return (r, i);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A removal after the newest value replays nothing, so the line is repainted
    /// over the window that now ends the cache.
    /// </remarks>
    public override void Rebuild(DateTime fromTimestamp)
    {
        lock (CacheLock)
        {
            base.Rebuild(fromTimestamp);

            int currentIndex = Cache.Count - 1;
            if (currentIndex >= LookbackPeriods - 1)
            {
                UpdateLineValues(currentIndex);
            }
        }
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        buffer.Clear();

        for (int p = Math.Max(0, restoreIndex - LookbackPeriods + 1); p <= restoreIndex; p++)
        {
            buffer.Enqueue(ProviderCache[p].Value);
        }
    }

    /// <summary>
    /// Called when items are pruned from the cache.
    /// Update globalIndexOffset to track removed items (like BufferList).
    /// </summary>
    /// <param name="toTimestamp">Timestamp of last item being removed.</param>
    protected override void PruneState(DateTime toTimestamp)
    {
        // runs after the cache front is removed
        int removedCount = lastCacheSize - Cache.Count;
        if (removedCount > 0)
        {
            globalIndexOffset += removedCount;
        }

        lastCacheSize = Cache.Count;
    }

    /// <summary>
    /// Updates Line values for the last LookbackPeriods results using the newest slope and intercept.
    /// </summary>
    /// <param name="currentIndex">Current index in the cache.</param>
    private void UpdateLineValues(int currentIndex)
    {
        SlopeResult last = Cache[currentIndex];
        int startIndex = currentIndex - LookbackPeriods + 1;

        // the value that just left the window loses its line
        int exitedIndex = startIndex - 1;
        if (exitedIndex >= 0 && Cache[exitedIndex].Line is not null)
        {
            Cache[exitedIndex] = Cache[exitedIndex] with { Line = null };
        }

        for (int p = startIndex; p <= currentIndex; p++)
        {
            int globalIndex = globalIndexOffset + p;
            decimal? line = DeMath.ToDecimal(((last.Slope * (globalIndex + 1)) + last.Intercept).NaN2Null());
            Cache[p] = Cache[p] with { Line = line };
        }
    }
}

public static partial class Slope
{
    /// <summary>
    /// Creates a Slope streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A Slope hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static SlopeHub ToSlopeHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
        => new(chainProvider, lookbackPeriods);
}
