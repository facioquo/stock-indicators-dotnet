namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Bar part selection from incremental bars.
/// </summary>
/// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="candlePart"/> is invalid.</exception>
public class BarPartList(CandlePart candlePart) : BufferList<TimeValue>, IIncrementFromBar, IBarPart
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BarPartList"/> class with initial bars.
    /// </summary>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="bars"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="candlePart"/> is invalid.</exception>
    /// <exception cref="OverflowException">Thrown when the bar prices that a composite <paramref name="candlePart"/> averages sum outside the <see cref="decimal"/> range.</exception>
    public BarPartList(CandlePart candlePart, IReadOnlyList<IBar> bars)
        : this(candlePart) => Add(bars);

    /// <inheritdoc />
    public CandlePart CandlePartSelection { get; } = BarParts.Validate(candlePart);

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        AddInternal(bar.ToBarPart(CandlePartSelection));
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

public static partial class BarParts
{
    /// <summary>
    /// Creates a buffer list for bar part selection.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="bars"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="candlePart"/> is invalid.</exception>
    /// <exception cref="OverflowException">Thrown when the bar prices that a composite <paramref name="candlePart"/> averages sum outside the <see cref="decimal"/> range.</exception>
    public static BarPartList ToBarPartList(
        this IReadOnlyList<IBar> bars,
        CandlePart candlePart)
        => new(candlePart) { bars };
}
