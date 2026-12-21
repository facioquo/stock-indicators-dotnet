namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Heikin-Ashi from incremental bar values.
/// </summary>
public class HeikinAshiList : BufferList<HeikinAshiResult>, IIncrementFromBar
{
    private decimal _prevOpen;
    private decimal _prevClose;

    /// <summary>
    /// Initializes a new instance of the <see cref="HeikinAshiList"/> class.
    /// </summary>
    public HeikinAshiList()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HeikinAshiList"/> class with initial bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="OverflowException">Thrown when a bar's prices sum outside the <see cref="decimal"/> range.</exception>
    public HeikinAshiList(IReadOnlyList<IBar> bars)
        : this() => Add(bars);

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        if (TotalCount == 0)
        {
            _prevOpen = bar.Open;
            _prevClose = bar.Close;
        }

        HeikinAshiResult r = HeikinAshi.Increment(bar, _prevOpen, _prevClose);
        AddInternal(r);

        _prevOpen = r.Open;
        _prevClose = r.Close;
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
}

public static partial class HeikinAshi
{
    /// <summary>
    /// Creates a buffer list for Heikin-Ashi calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="OverflowException">Thrown when a bar's prices sum outside the <see cref="decimal"/> range.</exception>
    public static HeikinAshiList ToHeikinAshiList(
        this IReadOnlyList<IBar> bars)
        => new() { bars };
}
