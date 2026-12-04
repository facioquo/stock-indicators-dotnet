namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the Fractal Chaos Bands (FCB) using a stream hub.
/// </summary>
public class FcbHub
    : StreamHub<IBar, FcbResult>, IFcb
{
    private decimal? _upperLine;
    private decimal? _lowerLine;

    internal FcbHub(
        IBarProvider<IBar> provider,
        int windowSpan) : base(provider)
    {
        Fcb.Validate(windowSpan);
        WindowSpan = windowSpan;
        Name = $"FCB({windowSpan})";

        // a fractal needs its window on both sides in the cache
        ValidateCacheSize((2 * windowSpan) + 1, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int WindowSpan { get; init; }

    /// <inheritdoc/>
    protected override (FcbResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (i >= 2 * WindowSpan)
        {
            Fcb.UpdateBands(ProviderCache, i - WindowSpan, WindowSpan, ref _upperLine, ref _lowerLine);
        }

        FcbResult r = new(
            Timestamp: item.Timestamp,
            UpperBand: _upperLine,
            LowerBand: _lowerLine);

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _upperLine = restoreIndex >= 0 ? Cache[restoreIndex].UpperBand : null;
        _lowerLine = restoreIndex >= 0 ? Cache[restoreIndex].LowerBand : null;
    }
}

public static partial class Fcb
{
    /// <summary>
    /// Creates a Fractal Chaos Bands (FCB) hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="windowSpan">Window span used for fractal detection.</param>
    /// <returns>An instance of <see cref="FcbHub"/>.</returns>
    public static FcbHub ToFcbHub(
       this IBarProvider<IBar> barProvider,
       int windowSpan = 2)
           => new(barProvider, windowSpan);
}
