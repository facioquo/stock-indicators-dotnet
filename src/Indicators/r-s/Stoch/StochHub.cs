namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Stochastic Oscillator.
/// </summary>
public class StochHub
    : StreamHub<IBar, StochResult>, IStoch
{
    private readonly StochState _state;

    // each period's count and raw %K, which a rollback cannot recompute once
    // the bars behind its lookback window are pruned
    private readonly RollbackRing<(int Periods, double RawK)> _rollback;

    // periods a rollback restores from kept bars, results, and the ring
    private readonly int _restoreSpan;

    /// <summary>
    /// Initializes a new instance of the <see cref="StochHub"/> class.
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
        _restoreSpan = Math.Max(1, Math.Max(Math.Max(lookbackPeriods, signalPeriods), smoothPeriods) - 1);
        _rollback = new(Math.Max(32, _restoreSpan + 1));

        Name = $"STOCH({lookbackPeriods},{signalPeriods},{smoothPeriods})";

        ValidateCacheSize(Math.Max(Math.Max(lookbackPeriods, signalPeriods), smoothPeriods), Name);
        KeepPruneBoundary(lookbackPeriods + smoothPeriods + signalPeriods);

        Reinitialize();
    }

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public int SignalPeriods { get; }

    /// <inheritdoc />
    public int SmoothPeriods { get; }

    /// <inheritdoc />
    public double KFactor { get; }

    /// <inheritdoc />
    public double DFactor { get; }

    /// <inheritdoc />
    public MaType MovingAverageType { get; }

    /// <inheritdoc/>
    protected override (StochResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double oscillator, double signal) = _state.Increment(
            (double)item.High, (double)item.Low, (double)item.Close);

        _rollback.Add(item.Timestamp, (_state.Periods, _state.RawK));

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

        if (TryRestoreFromRing(restoreIndex))
        {
            return;
        }

        // deeper than the ring: replay the windows that feed the signal; SMMA
        // carries only the prior oscillator and signal, which the kept results hold
        int start = FirstProviderAt(restoreIndex + 1 - (LookbackPeriods + SmoothPeriods + SignalPeriods));
        _state.Reset((int)(start + ProviderPrunedCount));

        for (int p = start; p <= restoreIndex; p++)
        {
            SetPrior(p - 1);

            IBar bar = ProviderAt(p);
            _ = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }

    /// <summary>
    /// Rebuilds the windows as of the restore point from kept bars, kept results,
    /// and the recorded raw %K, so a pruned provider cache still restores exactly.
    /// </summary>
    /// <param name="restoreIndex">Provider cache index of the restore point.</param>
    /// <returns>True when every period the windows need is still recorded.</returns>
    private bool TryRestoreFromRing(int restoreIndex)
    {
        int start = restoreIndex + 1 - _restoreSpan;

        // the ring keeps one entry per timestamp, not one per bar that shares it
        if (start < 0 || ProviderSharesTimestamps)
        {
            return false;
        }

        // look the periods up first, so a miss leaves the state untouched
        Span<(int Periods, double RawK)> recorded = _restoreSpan <= 64
            ? stackalloc (int, double)[_restoreSpan]
            : new (int, double)[_restoreSpan];

        for (int p = start; p <= restoreIndex; p++)
        {
            if (!_rollback.TryGet(ProviderCache[p].Timestamp, out recorded[p - start]))
            {
                return false;
            }
        }

        for (int p = start; p <= restoreIndex; p++)
        {
            IBar bar = ProviderCache[p];
            (int periods, double rawK) = recorded[p - start];
            _state.Restore(periods, (double)bar.High, (double)bar.Low, (double)bar.Close,
                rawK, Cache[p].Oscillator.Null2NaN());
        }

        SetPrior(restoreIndex);
        return true;
    }

    private void SetPrior(int index)
    {
        if (HasResultAt(index))
        {
            StochResult prior = ResultAt(index);
            _state.SetPrior(prior.Oscillator.Null2NaN(), prior.Signal.Null2NaN());
        }
    }

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"STOCH({LookbackPeriods},{SignalPeriods},{SmoothPeriods},{KFactor},{DFactor},{MovingAverageType})");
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
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods)
        => barProvider.ToStochHub(
            lookbackPeriods, signalPeriods, smoothPeriods,
            kFactor: 3, dFactor: 2, movingAverageType: MaType.SMA);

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
        int lookbackPeriods = 14,
        int signalPeriods = 3,
        int smoothPeriods = 3,
        double kFactor = 3,
        double dFactor = 2,
        MaType movingAverageType = MaType.SMA)
             => new(barProvider, lookbackPeriods, signalPeriods, smoothPeriods, kFactor, dFactor, movingAverageType);
}
