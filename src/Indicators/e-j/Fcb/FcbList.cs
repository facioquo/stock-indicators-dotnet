namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Fractal Chaos Bands (FCB) from incremental bar values.
/// </summary>
public class FcbList : BufferList<FcbResult>, IIncrementFromBar, IFcb
{
    private readonly List<IBar> _window;
    private decimal? _upperLine;
    private decimal? _lowerLine;

    /// <summary>
    /// Initializes a new instance of the <see cref="FcbList"/> class.
    /// </summary>
    /// <param name="windowSpan">Window span for the calculation. Default is 2.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="windowSpan"/> is invalid.</exception>
    public FcbList(
        int windowSpan = 2
    )
    {
        Fcb.Validate(windowSpan);
        WindowSpan = windowSpan;

        _window = [with((2 * windowSpan) + 1)];

        Name = $"FCB({windowSpan})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FcbList"/> class with initial bars.
    /// </summary>
    /// <param name="windowSpan">Window span for the calculation.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public FcbList(
        int windowSpan,
        IReadOnlyList<IBar> bars
    )
        : this(windowSpan) => Add(bars);

    /// <inheritdoc />
    public int WindowSpan { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        if (_window.Count == (2 * WindowSpan) + 1)
        {
            _window.RemoveAt(0);
        }

        _window.Add(bar);

        if (_window.Count == (2 * WindowSpan) + 1)
        {
            Fcb.UpdateBands(_window, WindowSpan, WindowSpan, ref _upperLine, ref _lowerLine);
        }

        AddInternal(new FcbResult(
            Timestamp: bar.Timestamp,
            UpperBand: _upperLine,
            LowerBand: _lowerLine));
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
        _window.Clear();
        _upperLine = null;
        _lowerLine = null;
    }
}

public static partial class Fcb
{
    /// <summary>
    /// Creates a buffer list for Fractal Chaos Bands (FCB) calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="windowSpan">Time span for the window</param>
    public static FcbList ToFcbList(
        this IReadOnlyList<IBar> bars,
        int windowSpan = 2)
        => new(windowSpan) { bars };
}
