namespace FacioQuo.Stock.Indicators;

/// <summary>
/// On-Balance Volume (OBV) from incremental bar values.
/// </summary>
public class ObvList : BufferList<ObvResult>, IIncrementFromBar
{
    private double _previousClose = double.NaN;
    private double _obvValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObvList"/> class.
    /// </summary>
    public ObvList() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="ObvList"/> class with initial bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public ObvList(IReadOnlyList<IBar> bars)
        : this() => Add(bars);

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        ObvResult result = Obv.Increment(
            bar.Timestamp,
            (double)bar.Close,
            (double)bar.Volume,
            _previousClose,
            _obvValue);

        _previousClose = (double)bar.Close;
        _obvValue = result.Obv;

        AddInternal(result);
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
        _previousClose = double.NaN;
        _obvValue = 0;
    }
}

public static partial class Obv
{
    /// <summary>
    /// Creates a buffer list for On-Balance Volume (OBV) calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public static ObvList ToObvList(
        this IReadOnlyList<IBar> bars)
        => new() { bars };
}
