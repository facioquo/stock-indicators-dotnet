namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a Williams %R stream hub.
/// </summary>
public class WilliamsRHub
    : StreamHub<IBar, WilliamsResult>, IWilliamsR
{
    private readonly StochState _state;

    internal WilliamsRHub(
        IStreamObservable<IBar> provider,
        int lookbackPeriods) : base(provider)
    {
        WilliamsR.Validate(lookbackPeriods);

        LookbackPeriods = lookbackPeriods;
        _state = new StochState(lookbackPeriods, 1, 1, MaType.SMA);

        Name = $"WILLR({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (WilliamsResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double oscillator, _) = _state.Increment(
            (double)item.High, (double)item.Low, (double)item.Close);

        WilliamsResult result = new(
            Timestamp: item.Timestamp,
            WilliamsR: oscillator.NaN2Null() - 100);

        return (result, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        for (int p = FirstProviderAt(restoreIndex + 1 - LookbackPeriods); p <= restoreIndex; p++)
        {
            IBar bar = ProviderAt(p);
            _ = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"WILLR({LookbackPeriods})");
}

public static partial class WilliamsR
{
    /// <summary>
    /// Converts the bar provider to a Williams %R hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A Williams %R hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static WilliamsRHub ToWilliamsRHub(
        this IStreamObservable<IBar> barProvider,
        int lookbackPeriods = 14)
             => new(barProvider, lookbackPeriods);
}
