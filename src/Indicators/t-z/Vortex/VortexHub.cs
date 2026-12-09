namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for creating Vortex Indicator hubs.
/// </summary>
public class VortexHub
    : StreamHub<IBar, VortexResult>, IVortex
{
    private readonly VortexState _state;

    internal VortexHub(
        IStreamObservable<IBar> provider,
        int lookbackPeriods) : base(provider)
    {
        Vortex.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"VORTEX({lookbackPeriods})";

        _state = new VortexState(lookbackPeriods);

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods + 1);

        Reinitialize();
    }

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (VortexResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double pvi, double nvi) = _state.Increment((double)item.High, (double)item.Low, (double)item.Close);
        return (new VortexResult(item.Timestamp, pvi.NaN2Null(), nvi.NaN2Null()), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        // the window holds the last LookbackPeriods movements, so it refills from the bar before them
        for (int p = FirstProviderAt(restoreIndex - LookbackPeriods); p <= restoreIndex; p++)
        {
            IBar bar = ProviderAt(p);
            _ = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"VORTEX({LookbackPeriods})");
}

public static partial class Vortex
{
    /// <summary>
    /// Converts the bar provider to a Vortex Indicator hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A Vortex Indicator hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static VortexHub ToVortexHub(
        this IStreamObservable<IBar> barProvider,
        int lookbackPeriods = 14)
             => new(barProvider, lookbackPeriods);
}
