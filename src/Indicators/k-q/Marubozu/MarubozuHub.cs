namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a hub for Marubozu candlestick pattern detection.
/// </summary>
public class MarubozuHub
    : StreamHub<IBar, CandleResult>, IMarubozu
{
    private readonly double _minBodyFraction;

    internal MarubozuHub(
        IStreamObservable<IBar> provider,
        double minBodyPercent) : base(provider)
    {
        Marubozu.Validate(minBodyPercent);
        MinBodyPercent = minBodyPercent;
        _minBodyFraction = minBodyPercent / 100;
        Name = $"MARUBOZU({minBodyPercent:F1})";

        ValidateCacheSize(1, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public double MinBodyPercent { get; }

    /// <inheritdoc/>
    protected override (CandleResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);
        return (Marubozu.Increment(item, _minBodyFraction), i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"MARUBOZU({MinBodyPercent})");
}

public static partial class Marubozu
{
    /// <summary>
    /// Creates a Marubozu hub from a bar provider.
    /// </summary>
    /// <param name="provider">Bar provider.</param>
    /// <param name="minBodyPercent">Minimum body percentage to qualify as a Marubozu. Default is 95.</param>
    /// <returns>A Marubozu hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the minBodyPercent is invalid.</exception>
    public static MarubozuHub ToMarubozuHub(
        this IStreamObservable<IBar> provider,
        double minBodyPercent = 95)
        => new(provider, minBodyPercent);
}
