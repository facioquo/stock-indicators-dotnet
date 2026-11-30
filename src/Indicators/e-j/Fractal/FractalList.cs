namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Williams Fractal from incremental bar values.
/// </summary>
public class FractalList : BufferList<FractalResult>, IIncrementFromBar, IFractal
{
    private readonly List<IBar> _bars;

    /// <summary>
    /// Initializes a new instance of the <see cref="FractalList"/> class.
    /// </summary>
    /// <param name="windowSpan">Number of periods to look back and forward for the calculation.</param>
    /// <param name="endType">Type of price to use for the calculation.</param>
    public FractalList(int windowSpan = 2, EndType endType = EndType.HighLow)
        : this(windowSpan, windowSpan, endType)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FractalList"/> class with different left and right spans.
    /// </summary>
    /// <param name="leftSpan">Number of periods to look back for the calculation.</param>
    /// <param name="rightSpan">Number of periods to look forward for the calculation.</param>
    /// <param name="endType">Type of price to use for the calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="endType"/> is invalid.</exception>
    public FractalList(int leftSpan, int rightSpan, EndType endType = EndType.HighLow)
    {
        Fractal.Validate(Math.Min(leftSpan, rightSpan));
        LeftSpan = leftSpan;
        RightSpan = rightSpan;
        EndType = endType;

        _bars = [];

        Name = FormattableString.Invariant($"FRACTAL({leftSpan}, {rightSpan}, {endType})");
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FractalList"/> class with initial bars.
    /// </summary>
    /// <param name="windowSpan">Number of periods to look back and forward for the calculation.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="endType">Type of price to use for the calculation.</param>
    public FractalList(int windowSpan, IReadOnlyList<IBar> bars, EndType endType = EndType.HighLow)
        : this(windowSpan, endType) => Add(bars);

    /// <summary>
    /// Initializes a new instance of the <see cref="FractalList"/> class with different spans and initial bars.
    /// </summary>
    /// <param name="leftSpan">Number of periods to look back for the calculation.</param>
    /// <param name="rightSpan">Number of periods to look forward for the calculation.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="endType">Type of price to use for the calculation.</param>
    public FractalList(int leftSpan, int rightSpan, IReadOnlyList<IBar> bars, EndType endType = EndType.HighLow)
        : this(leftSpan, rightSpan, endType) => Add(bars);

    /// <inheritdoc />
    public int LeftSpan { get; init; }

    /// <inheritdoc />
    public int RightSpan { get; init; }

    /// <inheritdoc />
    public EndType EndType { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        // keep only the bars one fractal window needs, whatever MaxListSize is
        _bars.Add(bar);
        if (_bars.Count > LeftSpan + RightSpan + 1)
        {
            _bars.RemoveAt(0);
        }

        AddInternal(new FractalResult(bar.Timestamp, null, null));

        // decide the bar that now has its full right wing; positions count pruned results
        int centerPosition = TotalCount - RightSpan - 1;
        if (centerPosition < LeftSpan)
        {
            return;
        }

        int i = _bars.Count - RightSpan - 1;
        (decimal? fractalBear, decimal? fractalBull) = Fractal.Evaluate(_bars, i, LeftSpan, RightSpan, EndType);

        int resultIndex = centerPosition - PrunedCount;
        if (resultIndex >= 0)
        {
            UpdateInternal(resultIndex, new FractalResult(_bars[i].Timestamp, fractalBear, fractalBull));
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
        _bars.Clear();
    }
}

public static partial class Fractal
{
    /// <summary>
    /// Creates a buffer list for Williams Fractal calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="windowSpan">Number of periods to look back and forward for the calculation.</param>
    /// <param name="endType">Type of price to use for the calculation.</param>
    /// <returns>An initialized <see cref="FractalList" />.</returns>
    public static FractalList ToFractalList(
        this IReadOnlyList<IBar> bars,
        int windowSpan = 2,
        EndType endType = EndType.HighLow)
        => new(windowSpan, bars, endType);

    /// <summary>
    /// Creates a buffer list for Williams Fractal calculations with different left and right spans.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="leftSpan">Number of periods to look back for the calculation.</param>
    /// <param name="rightSpan">Number of periods to look forward for the calculation.</param>
    /// <param name="endType">Type of price to use for the calculation.</param>
    /// <returns>An initialized <see cref="FractalList" />.</returns>
    public static FractalList ToFractalList(
        this IReadOnlyList<IBar> bars,
        int leftSpan,
        int rightSpan,
        EndType endType = EndType.HighLow)
        => new(leftSpan, rightSpan, bars, endType);
}
