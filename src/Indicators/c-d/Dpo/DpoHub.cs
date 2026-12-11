namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Detrended Price Oscillator (DPO) using a stream hub.
/// </summary>
/// <remarks>
/// DPO calculation at any position relies on data values before and after it in the timeline.
/// Therefore, it can only be calculated after sufficient subsequent data arrives and is
/// retroactively updated. For real-time processing, DPO values are initially null
/// (incalculable) and are updated as enough data becomes available with an offset delay.
/// Results maintain 1:1 correspondence with inputs.
/// </remarks>
public class DpoHub
    : ChainHub<IReusable, DpoResult>, IDpo
{
    internal DpoHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Dpo.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Offset = (lookbackPeriods / 2) + 1;
        Name = $"DPO({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(Math.Max(1, lookbackPeriods - Offset - 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public int Offset { get; }

    /// <remarks>
    /// DPO at any position requires an offset number of subsequent values for calculation.
    /// Emits results for all positions from Cache.Count to current index, calculating DPO when
    /// sufficient subsequent data is available, otherwise emitting null values.
    /// As new data arrives, retroactively recalculates earlier positions that now have sufficient data.
    /// Maintains 1:1 correspondence between inputs and outputs.
    /// </remarks>
    /// <inheritdoc />
    public override void OnAdd(IReusable item, bool notify, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (CacheLock)
        {
            int i = indexHint ?? ProviderCache.IndexOf(item, true);
            int startIndex = Cache.Count;

            // a new value completes the DPO of earlier positions, so rebuild from the first still null;
            // positions before the first DPO never have one
            int maxCalculableIndex = i - Offset;
            if (notify && startIndex > 0 && maxCalculableIndex >= 0)
            {
                for (int checkIndex = Math.Max(FirstDpoIndex(), maxCalculableIndex - LookbackPeriods);
                    checkIndex <= Math.Min(maxCalculableIndex, startIndex - 1);
                    checkIndex++)
                {
                    if (Cache[checkIndex].Dpo is null)
                    {
                        // already the first changed position, so skip the offset this hub's Rebuild adds
                        base.Rebuild(ProviderCache[checkIndex].Timestamp);
                        return;
                    }
                }
            }

            // emit one result per provider value, null while it lacks lookahead
            for (int dpoIndex = startIndex; dpoIndex <= i; dpoIndex++)
            {
                AppendCache(CalculateDpoAtIndex(dpoIndex), notify);
            }
        }
    }

    /// <summary>
    /// Calculates DPO result for a specific index position.
    /// </summary>
    /// <param name="dpoIndex">DPO value to calculate (index position).</param>
    private DpoResult CalculateDpoAtIndex(int dpoIndex)
    {
        IReusable target = ProviderCache[dpoIndex];
        int smaIndex = dpoIndex + Offset;

        if (dpoIndex < FirstDpoIndex() || smaIndex >= ProviderCache.Count)
        {
            return new DpoResult(target.Timestamp);
        }

        double? sma = Sma.Increment(ProviderHistory, LookbackPeriods, ProviderHistoryIndex(smaIndex)).NaN2Null();
        return new DpoResult(target.Timestamp, (target.Value - sma).NaN2Null(), sma);
    }

    // cache index of the first position with a DPO, counted in the hub's whole timeline
    private int FirstDpoIndex()
        => (int)Math.Max(0, LookbackPeriods - Offset - 1 - ProviderPrunedCount);

    /// <inheritdoc/>
    protected override (DpoResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);
        DpoResult result = CalculateDpoAtIndex(i);
        return (result, i);
    }

    /// <summary>
    /// Rebuilds the cache from a specific timestamp, adjusting for DPO's backward offset.
    /// </summary>
    /// <param name="fromTimestamp">Point in time to rebuild from.</param>
    /// <remarks>
    /// DPO requires lookahead data for calculation: DPO[i] = Value[i] - SMA[i + offset].
    /// When provider history is mutated (Add/Remove), downstream observers need to be
    /// notified from the adjusted position that accounts for the backward offset.
    /// This ensures chained observers recalculate all affected positions.
    /// </remarks>
    public override void Rebuild(DateTime fromTimestamp)
    {
        // a removal after the newest value leaves no index at or after the timestamp
        int mutationIndex = ProviderCache.IndexGte(fromTimestamp);
        if (mutationIndex < 0)
        {
            mutationIndex = ProviderCache.Count;
        }

        int firstAffectedIndex = Math.Max(0, mutationIndex - Offset);
        if (firstAffectedIndex < mutationIndex)
        {
            fromTimestamp = ProviderCache[firstAffectedIndex].Timestamp;
        }

        base.Rebuild(fromTimestamp);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"DPO({LookbackPeriods})");
}

/// <summary>
/// Provides methods for creating DPO hubs.
/// </summary>
public static partial class Dpo
{
    /// <summary>
    /// Converts the chain provider to a DPO hub.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A DPO hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static DpoHub ToDpoHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
             => new(chainProvider, lookbackPeriods);
}
