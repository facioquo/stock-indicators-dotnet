namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Fisher Transform indicator using a stream hub.
/// </summary>
public class FisherTransformHub
    : ChainHub<IReusable, FisherTransformResult>, IFisherTransform
{

    private readonly List<double> xv = []; // value transform (intermediate state)
    private CircularDoubleBuffer _priceBuffer;
    private int _sinceNaN = int.MaxValue; // periods since the latest NaN price

    internal FisherTransformHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods = 10) : base(provider)
    {
        FisherTransform.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _priceBuffer = new CircularDoubleBuffer(lookbackPeriods);
        Name = $"FISHER({lookbackPeriods})";

        // Validate cache size for warmup requirements
        ValidateCacheSize(lookbackPeriods, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }
    /// <inheritdoc/>
    protected override (FisherTransformResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        while (xv.Count <= i)
        {
            xv.Add(0);
        }

        double currentValue = item.Hl2OrValue();
        Track(currentValue);

        double maxPrice = double.NaN;
        double minPrice = double.NaN;

        // a NaN in the lookback window leaves min/max NaN, as in the static series
        if (_sinceNaN >= LookbackPeriods)
        {
            maxPrice = _priceBuffer.GetMax();
            minPrice = _priceBuffer.GetMin();
        }

        double prevFisher = i > 0 ? Cache[i - 1].Fisher : double.NaN;

        (xv[i], double fisher) = FisherTransform.Increment(
            currentValue, minPrice, maxPrice, i > 0 ? xv[i - 1] : 0, prevFisher);

        FisherTransformResult r = new(
            Timestamp: item.Timestamp,
            Fisher: fisher,
            Trigger: prevFisher.NaN2Null());

        return (r, i);
    }

    /// <summary>
    /// Restores the rolling window and xv state up to the specified timestamp.
    /// </summary>
    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _priceBuffer.Clear();
        _sinceNaN = int.MaxValue;

        if (restoreIndex < 0)
        {
            xv.Clear();
            return;
        }

        int keepCount = restoreIndex + 1;
        if (keepCount < xv.Count)
        {
            xv.RemoveRange(keepCount, xv.Count - keepCount);
        }

        int startIdx = Math.Max(0, restoreIndex + 1 - LookbackPeriods);

        for (int p = startIdx; p <= restoreIndex; p++)
        {
            Track(ProviderCache[p].Hl2OrValue());
        }
    }

    /// <summary>
    /// Adds a price to the rolling window, or counts it as a NaN gap.
    /// </summary>
    /// <param name="price">Price value for the period.</param>
    private void Track(double price)
    {
        if (double.IsNaN(price))
        {
            _sinceNaN = 0;
            return;
        }

        _priceBuffer.Add(price);

        if (_sinceNaN < int.MaxValue)
        {
            _sinceNaN++;
        }
    }

    /// <inheritdoc/>
    protected override void PruneState(DateTime toTimestamp)
    {
        int targetSize = Cache.Count;
        if (xv.Count > targetSize)
        {
            int excessCount = xv.Count - targetSize;
            xv.RemoveRange(0, excessCount);
        }
    }
}

public static partial class FisherTransform
{
    /// <summary>
    /// Creates a Fisher Transform streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Number of periods to look back for the calculation. Default is 10.</param>
    /// <returns>A Fisher Transform hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static FisherTransformHub ToFisherTransformHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 10)
             => new(chainProvider, lookbackPeriods);
}
