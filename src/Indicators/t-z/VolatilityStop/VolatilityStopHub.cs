namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the Volatility Stop using a stream hub.
/// </summary>
public class VolatilityStopHub
    : StreamHub<IBar, VolatilityStopResult>, IVolatilityStop
{
    private readonly VolatilityStopState _state;

    // ATR of the last period
    private double _prevAtr = double.NaN;

    internal VolatilityStopHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods,
        double multiplier) : base(provider)
    {
        VolatilityStop.Validate(lookbackPeriods, multiplier);

        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;
        _state = new VolatilityStopState(lookbackPeriods, multiplier);
        Name = $"VOLATILITY-STOP({lookbackPeriods},{multiplier})";

        ValidateCacheSize(lookbackPeriods + 1, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc/>
    public double Multiplier { get; init; }

    /// <inheritdoc/>
    protected override (VolatilityStopResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        bool hadStop = _state.FirstStopFound;
        VolatilityStopResult r = Increment(i);

        if (hadStop || !_state.FirstStopFound)
        {
            return (r, i);
        }

        for (int p = 0; p < Math.Min(i, Cache.Count); p++)
        {
            Cache[p] = Cache[p].Unset();
        }

        return (r.Unset(), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();
        _prevAtr = double.NaN;

        // the significant close and ATR are path dependent, so they replay from the start
        VolatilityStopResult[] replayed = new VolatilityStopResult[restoreIndex + 1];
        for (int i = 0; i <= restoreIndex; i++)
        {
            replayed[i] = Increment(i);
        }

        // rows cleared for a first stop that is now gone show their values again
        if (!_state.FirstStopFound)
        {
            for (int i = 0; i <= restoreIndex && i < Cache.Count; i++)
            {
                Cache[i] = replayed[i];
            }
        }
    }

    // SAR uses the prior period's ATR, as the series does
    private VolatilityStopResult Increment(int i)
    {
        IBar bar = ProviderCache[i];
        double prevAtr = _prevAtr;

        if (i >= LookbackPeriods)
        {
            _prevAtr = Atr.Increment(LookbackPeriods, ProviderCache, i, _prevAtr);
        }

        return _state.Increment(bar.Timestamp, (double)bar.Close, prevAtr);
    }
}

public static partial class VolatilityStop
{
    /// <summary>
    /// Creates a Volatility Stop hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Number of lookback periods.</param>
    /// <param name="multiplier">Multiplier used to scale ATR for SAR.</param>
    /// <returns>An instance of <see cref="VolatilityStopHub"/>.</returns>
    public static VolatilityStopHub ToVolatilityStopHub(
       this IBarProvider<IBar> barProvider,
       int lookbackPeriods = 7,
       double multiplier = 3)
           => new(barProvider, lookbackPeriods, multiplier);
}
