namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Volatility Stop from incremental bars.
/// </summary>
public class VolatilityStopList : BufferList<VolatilityStopResult>, IIncrementFromBar
{
    private readonly AtrList _atrList;
    private readonly VolatilityStopState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="VolatilityStopList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the Average True Range.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="multiplier"/> is invalid.</exception>
    public VolatilityStopList(int lookbackPeriods = 7, double multiplier = 3)
    {
        VolatilityStop.Validate(lookbackPeriods, multiplier);
        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;
        _atrList = new AtrList(lookbackPeriods);
        _state = new VolatilityStopState(lookbackPeriods, multiplier);

        Name = $"VOLATILITYSTOP({lookbackPeriods}, {multiplier})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="VolatilityStopList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the Average True Range.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public VolatilityStopList(int lookbackPeriods, double multiplier, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods, multiplier) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public double Multiplier { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        double prevAtr = _atrList.Count > 0 ? _atrList[^1].Atr.Null2NaN() : double.NaN;
        _atrList.Add(bar);

        bool hadStop = _state.FirstStopFound;
        AddInternal(_state.Increment(bar.Timestamp, (double)bar.Close, prevAtr));

        if (!hadStop && _state.FirstStopFound)
        {
            // rows pruned off the front shift the index of the first row to clear
            for (int i = Math.Max(0, LookbackPeriods - (TotalCount - Count)); i < Count; i++)
            {
                UpdateInternal(i, this[i].Unset());
            }
        }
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

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _atrList.Clear();
        _state.Reset();
    }

    /// <inheritdoc />
    protected override void PruneList()
    {
        // inner lists only need the newest rows; bound them with the outer list
        _atrList.MaxListSize = Math.Max(LookbackPeriods + 1, MaxListSize + 1);

        base.PruneList();
    }
}

public static partial class VolatilityStop
{
    /// <summary>
    /// Creates a buffer list for Volatility Stop calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for calculation</param>
    public static VolatilityStopList ToVolatilityStopList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 7,
        double multiplier = 3)
        => new(lookbackPeriods, multiplier) { bars };
}
