namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Stochastic Oscillator.
/// </summary>
public class StochHub
    : StreamHub<IBar, StochResult>, IStoch
{
    private readonly StochState _state;

    internal StochHub(
        IStreamObservable<IBar> provider,
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods) : this(provider, lookbackPeriods, signalPeriods, smoothPeriods, 3, 2, MaType.SMA)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StochHub"/> class with extended parameters.
    /// </summary>
    /// <param name="provider">Bar provider.</param>
    /// <param name="lookbackPeriods">Lookback period for the oscillator.</param>
    /// <param name="signalPeriods">Signal period for the oscillator.</param>
    /// <param name="smoothPeriods">Smoothing period for the oscillator.</param>
    /// <param name="kFactor">K factor for the Stochastic calculation.</param>
    /// <param name="dFactor">D factor for the Stochastic calculation.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    internal StochHub(
        IStreamObservable<IBar> provider,
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods,
        double kFactor,
        double dFactor,
        MaType movingAverageType) : base(provider)
    {
        Stoch.Validate(lookbackPeriods, signalPeriods, smoothPeriods, kFactor, dFactor, movingAverageType);

        LookbackPeriods = lookbackPeriods;
        SignalPeriods = signalPeriods;
        SmoothPeriods = smoothPeriods;
        KFactor = kFactor;
        DFactor = dFactor;
        MovingAverageType = movingAverageType;

        _state = new StochState(lookbackPeriods, signalPeriods, smoothPeriods, movingAverageType);

        Name = $"STOCH({lookbackPeriods},{signalPeriods},{smoothPeriods})";

        ValidateCacheSize(Math.Max(Math.Max(lookbackPeriods, signalPeriods), smoothPeriods), Name);

        Reinitialize();
    }

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public int SignalPeriods { get; init; }

    /// <inheritdoc />
    public int SmoothPeriods { get; init; }

    /// <inheritdoc />
    public double KFactor { get; init; }

    /// <inheritdoc />
    public double DFactor { get; init; }

    /// <inheritdoc />
    public MaType MovingAverageType { get; init; }

    /// <inheritdoc/>
    protected override (StochResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double oscillator, double signal) = _state.Increment(
            i, (double)item.High, (double)item.Low, (double)item.Close);

        StochResult result = new(
            Timestamp: item.Timestamp,
            Oscillator: oscillator.NaN2Null(),
            Signal: signal.NaN2Null(),
            PercentJ: ((KFactor * oscillator) - (DFactor * signal)).NaN2Null());

        return (result, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        // replaying the windows that feed the signal is enough: SMMA carries
        // only the prior oscillator and signal, which the kept results hold
        // a pruned provider cache shorter than this replay leaves the revised bar null (#2505)
        int start = Math.Max(0, restoreIndex + 1 - (LookbackPeriods + SmoothPeriods + SignalPeriods));

        for (int p = start; p <= restoreIndex; p++)
        {
            if (p > 0)
            {
                StochResult prior = Cache[p - 1];
                _state.SetPrior(prior.Oscillator.Null2NaN(), prior.Signal.Null2NaN());
            }

            IBar bar = ProviderCache[p];
            _ = _state.Increment(p, (double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }
}

public static partial class Stoch
{
    /// <summary>
    /// Converts the bar provider to a Stochastic Oscillator hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Lookback period for the oscillator.</param>
    /// <param name="signalPeriods">Signal period for the oscillator.</param>
    /// <param name="smoothPeriods">Smoothing period for the oscillator.</param>
    /// <returns>A Stochastic Oscillator hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static StochHub ToStochHub(
        this IStreamObservable<IBar> barProvider,
        int lookbackPeriods = 14,
        int signalPeriods = 3,
        int smoothPeriods = 3)
             => new(barProvider, lookbackPeriods, signalPeriods, smoothPeriods);

    /// <summary>
    /// Converts the bar provider to a Stochastic Oscillator hub with extended parameters.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Lookback period for the oscillator.</param>
    /// <param name="signalPeriods">Signal period for the oscillator.</param>
    /// <param name="smoothPeriods">Smoothing period for the oscillator.</param>
    /// <param name="kFactor">K factor for the Stochastic calculation.</param>
    /// <param name="dFactor">D factor for the Stochastic calculation.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <returns>A Stochastic Oscillator hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static StochHub ToStochHub(
        this IStreamObservable<IBar> barProvider,
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods,
        double kFactor = 3,
        double dFactor = 2,
        MaType movingAverageType = MaType.SMA)
             => new(barProvider, lookbackPeriods, signalPeriods, smoothPeriods, kFactor, dFactor, movingAverageType);
}
