namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for identifying Doji candlestick patterns.
/// </summary>
public class DojiHub
    : StreamHub<IBar, CandleResult>, IDoji
{
    private readonly double _maxPriceChangeFraction;

    internal DojiHub(
        IStreamObservable<IBar> provider,
        double maxPriceChangePercent) : base(provider)
    {
        Doji.Validate(maxPriceChangePercent);
        MaxPriceChangePercent = maxPriceChangePercent;
        _maxPriceChangeFraction = maxPriceChangePercent / 100;
        Name = $"DOJI({maxPriceChangePercent:F1})";

        ValidateCacheSize(1, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public double MaxPriceChangePercent { get; }

    /// <inheritdoc/>
    protected override (CandleResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);
        return (Doji.Increment(item, _maxPriceChangeFraction), i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"DOJI({MaxPriceChangePercent})");
}

public static partial class Doji
{
    /// <summary>
    /// Creates a Doji hub from a bar provider.
    /// </summary>
    /// <param name="provider">Bar provider.</param>
    /// <param name="maxPriceChangePercent">Maximum absolute percent difference in open and close price. Default is 0.1.</param>
    /// <returns>A Doji hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the maxPriceChangePercent is invalid.</exception>
    public static DojiHub ToDojiHub(
        this IStreamObservable<IBar> provider,
        double maxPriceChangePercent = 0.1)
        => new(provider, maxPriceChangePercent);
}
