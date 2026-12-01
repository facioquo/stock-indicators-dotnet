namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Stochastic Oscillator from incremental bar values.
/// </summary>
public class StochList : BufferList<StochResult>, IIncrementFromBar, IStoch
{
    private readonly StochState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="StochList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods to look back for the oscillator calculation.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <param name="smoothPeriods">Number of periods for smoothing the oscillator.</param>
    /// <param name="kFactor">K factor for the Stochastic calculation.</param>
    /// <param name="dFactor">D factor for the Stochastic calculation.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="movingAverageType"/> is invalid.</exception>
    public StochList(
        int lookbackPeriods = 14,
        int signalPeriods = 3,
        int smoothPeriods = 3,
        double kFactor = 3,
        double dFactor = 2,
        MaType movingAverageType = MaType.SMA)
    {
        Stoch.Validate(lookbackPeriods, signalPeriods, smoothPeriods, kFactor, dFactor, movingAverageType);

        LookbackPeriods = lookbackPeriods;
        SignalPeriods = signalPeriods;
        SmoothPeriods = smoothPeriods;
        KFactor = kFactor;
        DFactor = dFactor;
        MovingAverageType = movingAverageType;

        _state = new StochState(lookbackPeriods, signalPeriods, smoothPeriods, movingAverageType);

        Name = FormattableString.Invariant($"STOCH({lookbackPeriods}, {signalPeriods}, {smoothPeriods}, {kFactor}, {dFactor}, {movingAverageType})");
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StochList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods to look back for the oscillator calculation.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <param name="smoothPeriods">Number of periods for smoothing the oscillator.</param>
    /// <param name="kFactor">K factor for the Stochastic calculation.</param>
    /// <param name="dFactor">D factor for the Stochastic calculation.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public StochList(
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods,
        double kFactor,
        double dFactor,
        MaType movingAverageType,
        IReadOnlyList<IBar> bars)
        : this(lookbackPeriods, signalPeriods, smoothPeriods, kFactor, dFactor, movingAverageType) => Add(bars);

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

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        Add(bar.Timestamp, (double)bar.High, (double)bar.Low, (double)bar.Close);
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);

        for (int i = 0; i < bars.Count; i++)
        {
            Add(bars[i]);
        }
    }

    /// <summary>
    /// Adds a new bar data point for Stochastic calculation.
    /// </summary>
    /// <param name="timestamp">Timestamp of the data point.</param>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    public void Add(DateTime timestamp, double high, double low, double close)
    {
        (double oscillator, double signal) = _state.Increment(TotalCount, high, low, close);

        AddInternal(new StochResult(
            Timestamp: timestamp,
            Oscillator: oscillator.NaN2Null(),
            Signal: signal.NaN2Null(),
            PercentJ: ((KFactor * oscillator) - (DFactor * signal)).NaN2Null()));
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _state.Reset();
    }
}
