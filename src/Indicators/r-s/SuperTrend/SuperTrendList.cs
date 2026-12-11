namespace FacioQuo.Stock.Indicators;

/// <summary>
/// SuperTrend indicator from incremental bars.
/// </summary>
public class SuperTrendList : BufferList<SuperTrendResult>, IIncrementFromBar
{
    private readonly AtrList _atrList;
    private readonly SuperTrendState _state;
    private double _prevClose = double.NaN;

    /// <summary>
    /// Initializes a new instance of the <see cref="SuperTrendList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="multiplier"/> is invalid.</exception>
    public SuperTrendList(int lookbackPeriods = 10, double multiplier = 3)
    {
        SuperTrend.Validate(lookbackPeriods, multiplier);
        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;

        _atrList = new AtrList(lookbackPeriods);
        _state = new SuperTrendState(multiplier);

        Name = $"SUPERTREND({lookbackPeriods}, {multiplier})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SuperTrendList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public SuperTrendList(int lookbackPeriods, double multiplier, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods, multiplier) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public double Multiplier { get; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        _atrList.Add(bar);
        double close = (double)bar.Close;

        AddInternal(TotalCount < LookbackPeriods
            ? new SuperTrendResult(bar.Timestamp, null, null, null)
            : _state.Increment(
                bar.Timestamp, (double)bar.High, (double)bar.Low, close,
                _prevClose, _atrList[^1].Atr.Null2NaN()));

        _prevClose = close;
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

public static partial class SuperTrend
{
    /// <summary>
    /// Creates a buffer list for SuperTrend calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for calculation</param>
    public static SuperTrendList ToSuperTrendList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 10,
        double multiplier = 3)
        => new(lookbackPeriods, multiplier, bars);
}
