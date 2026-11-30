namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Williams %R from incremental bar values.
/// </summary>
public class WilliamsRList : BufferList<WilliamsResult>, IIncrementFromBar, IWilliamsR
{
    private readonly StochState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="WilliamsRList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public WilliamsRList(
        int lookbackPeriods = 14)
    {
        WilliamsR.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _state = new StochState(lookbackPeriods, 1, 1, MaType.SMA);

        Name = $"WILLIAMSR({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WilliamsRList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public WilliamsRList(
        int lookbackPeriods,
        IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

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
    /// Adds a new bar data point for Williams %R calculation.
    /// </summary>
    /// <param name="timestamp">Timestamp of the data point.</param>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    public void Add(DateTime timestamp, double high, double low, double close)
    {
        (double oscillator, _) = _state.Increment(TotalCount, high, low, close);

        AddInternal(new WilliamsResult(
            Timestamp: timestamp,
            WilliamsR: oscillator.NaN2Null() - 100));
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _state.Reset();
    }
}
