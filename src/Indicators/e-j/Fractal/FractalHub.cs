namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the Williams Fractal indicator using a stream hub.
/// </summary>
public class FractalHub
    : StreamHub<IBar, FractalResult>, IFractal
{
    internal FractalHub(
        IBarProvider<IBar> provider,
        int windowSpan,
        EndType endType) : this(provider, windowSpan, windowSpan, endType)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FractalHub"/> class with different left and right spans.
    /// </summary>
    /// <param name="provider">Bar provider.</param>
    /// <param name="leftSpan">Number of periods to look back for the calculation.</param>
    /// <param name="rightSpan">Number of periods to look forward for the calculation.</param>
    /// <param name="endType">Type of price to use for the calculation.</param>
    internal FractalHub(
        IBarProvider<IBar> provider,
        int leftSpan,
        int rightSpan,
        EndType endType) : base(provider)
    {
        // Validate both spans independently
        Fractal.Validate(leftSpan);
        Fractal.Validate(rightSpan);

        LeftSpan = leftSpan;
        RightSpan = rightSpan;
        EndType = endType;
        Name = $"FRACTAL({leftSpan},{rightSpan},{endType.ToString().ToUpperInvariant()})";

        int requiredWarmup = leftSpan + rightSpan + 1;
        ValidateCacheSize(requiredWarmup, Name);
        KeepPruneBoundary(leftSpan);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LeftSpan { get; }

    /// <inheritdoc/>
    public int RightSpan { get; }

    /// <inheritdoc/>
    public EndType EndType { get; }

    /// <inheritdoc/>
    public override void OnAdd(IBar item, bool notify, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (CacheLock)
        {
            base.OnAdd(item, notify, indexHint);

            // the bar RightSpan back now has its full right wing
            int i = indexHint ?? ProviderCache.IndexOf(item, true);
            int targetIndex = i - RightSpan;

            if (targetIndex >= 0 && targetIndex + ProviderPrunedCount >= LeftSpan && targetIndex < Cache.Count)
            {
                FractalResult existing = Cache[targetIndex];

                if (existing.FractalBear is null && existing.FractalBull is null)
                {
                    (FractalResult updated, int _) = ToIndicator(ProviderCache[targetIndex], targetIndex);
                    Cache[targetIndex] = updated;

                    if (notify && (updated.FractalBear is not null || updated.FractalBull is not null))
                    {
                        NotifyObserversOnRebuild(updated.Timestamp);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Rebuilds the cache from a specific timestamp, starting early enough to
    /// re-evaluate the fractals whose right wing includes the changed bar.
    /// </summary>
    /// <param name="fromTimestamp">Point in time to rebuild from.</param>
    public override void Rebuild(DateTime fromTimestamp)
    {
        // a removal after the newest bar leaves no index at or after the timestamp
        int mutationIndex = ProviderCache.IndexGte(fromTimestamp);
        if (mutationIndex < 0)
        {
            mutationIndex = ProviderCache.Count;
        }

        int firstAffectedIndex = Math.Max(0, mutationIndex - RightSpan);
        if (firstAffectedIndex < mutationIndex)
        {
            fromTimestamp = ProviderCache[firstAffectedIndex].Timestamp;
        }

        base.Rebuild(fromTimestamp);
    }

    /// <inheritdoc/>
    protected override (FractalResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);
        int length = ProviderCache.Count;

        (decimal? fractalBear, decimal? fractalBull)
            = i + ProviderPrunedCount + 1 > LeftSpan && i + 1 <= length - RightSpan
            ? Fractal.Evaluate(ProviderHistory, ProviderHistoryIndex(i), LeftSpan, RightSpan, EndType)
            : (null, null);

        FractalResult result = new(item.Timestamp, fractalBear, fractalBull);

        return (result, i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"FRACTAL({LeftSpan},{RightSpan},{EndType})");
}

public static partial class Fractal
{
    /// <summary>
    /// Creates a Fractal hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="windowSpan">Window span used for both left and right spans.</param>
    /// <param name="endType">Price end type to use.</param>
    /// <returns>An instance of <see cref="FractalHub"/>.</returns>
    public static FractalHub ToFractalHub(
       this IBarProvider<IBar> barProvider,
       int windowSpan = 2,
       EndType endType = EndType.HighLow)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new(barProvider, windowSpan, endType);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FractalHub"/> class with different left and right spans.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="leftSpan">Number of periods to look back for the calculation.</param>
    /// <param name="rightSpan">Number of periods to look forward for the calculation.</param>
    /// <param name="endType">Type of price to use for the calculation. Default is <see cref="EndType.HighLow"/>.</param>
    /// <returns>An instance of <see cref="FractalHub"/>.</returns>
    public static FractalHub ToFractalHub(
       this IBarProvider<IBar> barProvider,
       int leftSpan,
       int rightSpan,
       EndType endType = EndType.HighLow)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new(barProvider, leftSpan, rightSpan, endType);
    }
}
