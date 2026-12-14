namespace FacioQuo.Stock.Indicators;

/// <summary>
/// ATR Trailing Stop from incremental bar values.
/// </summary>
public class AtrStopList : BufferList<AtrStopResult>, IIncrementFromBar, IAtrStop
{
    private readonly AtrList _atrList;
    private readonly AtrStopState _state;
    private double _prevClose = double.NaN;

    /// <summary>
    /// Initializes a new instance of the <see cref="AtrStopList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="endType">Candle threshold point to use for reversals.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="endType"/> is invalid.</exception>
    public AtrStopList(
        int lookbackPeriods = 21,
        double multiplier = 3,
        EndType endType = EndType.Close)
    {
        AtrStop.Validate(lookbackPeriods, multiplier);
        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;
        EndType = endType;

        _atrList = new AtrList(lookbackPeriods);
        _state = new AtrStopState(multiplier, endType);

        Name = FormattableString.Invariant($"ATRSTOP({lookbackPeriods}, {multiplier}, {endType})");
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AtrStopList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="endType">Candle threshold point to use for reversals.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public AtrStopList(
        int lookbackPeriods,
        double multiplier,
        EndType endType,
        IReadOnlyList<IBar> bars)
        : this(lookbackPeriods, multiplier, endType) => Add(bars);

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double Multiplier { get; }

    /// <inheritdoc/>
    public EndType EndType { get; }

    /// <summary>
    /// Adds a new bar to the AtrStop list.
    /// </summary>
    /// <param name="bar">Bar to add.</param>
    /// <exception cref="ArgumentNullException">Thrown when the bar is null.</exception>
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        _atrList.Add(bar);
        double close = (double)bar.Close;

        AddInternal(TotalCount < LookbackPeriods
            ? new AtrStopResult(bar.Timestamp)
            : _state.Increment(
                TotalCount == LookbackPeriods, bar.Timestamp, (double)bar.High, (double)bar.Low, close,
                _prevClose, _atrList[^1].Atr.Null2NaN()));

        _prevClose = close;
    }

    /// <summary>
    /// Adds a list of bars to the AtrStop list.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    public void Add(IReadOnlyList<IBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);

        for (int i = 0; i < bars.Count; i++)
        {
            Add(bars[i]);
        }
    }

    /// <summary>
    /// Clears the list and resets internal buffers so the instance can be reused.
    /// </summary>
    public override void Clear()
    {
        base.Clear();
        _atrList.Clear();
        _state.Reset();
        _prevClose = double.NaN;
    }

    /// <inheritdoc />
    protected override void PruneList()
    {
        // inner lists only need the newest rows; bound them with the outer list
        _atrList.MaxListSize = Math.Max(LookbackPeriods + 1, MaxListSize + 1);

        base.PruneList();
    }
}

public static partial class AtrStop
{
    /// <summary>
    /// Creates a buffer list for ATR Trailing Stop calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="endType">Candle threshold point to use for reversals.</param>
    /// <returns>An AtrStopList instance pre-populated with historical data.</returns>
    /// <exception cref="ArgumentNullException">Thrown when bars is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static AtrStopList ToAtrStopList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 21,
        double multiplier = 3,
        EndType endType = EndType.Close)
        => new(lookbackPeriods, multiplier, endType) { bars };
}
