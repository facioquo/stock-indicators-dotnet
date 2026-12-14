namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Fisher Transform indicator using a stream hub.
/// </summary>
public class FisherTransformHub
    : ChainHub<IReusable, FisherTransformResult>, IFisherTransform
{
    private readonly List<double> xv = []; // value transform (intermediate state)
    private CircularDoubleBuffer _priceBuffer;
    private bool _afterNaN; // the window restarted at a NaN price, so it must fill again
    private double _boundaryXv; // value transform of the newest pruned item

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
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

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
        if (_priceBuffer.IsFull || !_afterNaN)
        {
            maxPrice = _priceBuffer.GetMax();
            minPrice = _priceBuffer.GetMin();
        }

        double prevFisher = HasResultAt(i - 1) ? ResultAt(i - 1).Fisher : double.NaN;
        double prevXv = i > 0 ? xv[i - 1] : ProviderPrunedCount > 0 ? _boundaryXv : 0;

        (xv[i], double fisher) = FisherTransform.Increment(
            currentValue, minPrice, maxPrice, prevXv, prevFisher);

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
        _afterNaN = false;

        int keepCount = restoreIndex + 1;
        if (keepCount < xv.Count)
        {
            xv.RemoveRange(keepCount, xv.Count - keepCount);
        }

        for (int p = restoreIndex + 1 - LookbackPeriods; p <= restoreIndex; p++)
        {
            if (HasProviderAt(p))
            {
                Track(ProviderAt(p).Hl2OrValue());
            }
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        if (providerCount <= xv.Count)
        {
            _boundaryXv = xv[providerCount - 1];
        }
    }

    /// <summary>
    /// Adds a price to the rolling window, or restarts the window at a NaN.
    /// </summary>
    /// <param name="price">Price value for the period.</param>
    private void Track(double price)
    {
        if (double.IsNaN(price))
        {
            _priceBuffer.Clear();
            _afterNaN = true;
            return;
        }

        _priceBuffer.Add(price);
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

    // the value transform at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => writer.Write(_boundaryXv);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
    {
        double boundaryXv = reader.ReadDouble();
        return () => _boundaryXv = boundaryXv;
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"FISHER({LookbackPeriods})");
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
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static FisherTransformHub ToFisherTransformHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 10)
             => new(chainProvider, lookbackPeriods);
}
