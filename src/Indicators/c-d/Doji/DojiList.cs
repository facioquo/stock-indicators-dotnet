namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Doji candlestick pattern from incremental bars.
/// </summary>
public class DojiList : BufferList<CandleResult>, IIncrementFromBar, IDoji
{
    private readonly double _maxPriceChangeFraction;

    /// <summary>
    /// Initializes a new instance of the <see cref="DojiList"/> class.
    /// </summary>
    /// <param name="maxPriceChangePercent">Maximum absolute percent difference in open and close price.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxPriceChangePercent"/> is invalid.</exception>
    public DojiList(double maxPriceChangePercent = 0.1)
    {
        Doji.Validate(maxPriceChangePercent);
        MaxPriceChangePercent = maxPriceChangePercent;
        _maxPriceChangeFraction = maxPriceChangePercent / 100;

        Name = $"DOJI({maxPriceChangePercent})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DojiList"/> class with initial bars.
    /// </summary>
    /// <param name="maxPriceChangePercent">Maximum absolute percent difference in open and close price.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public DojiList(double maxPriceChangePercent, IReadOnlyList<IBar> bars)
        : this(maxPriceChangePercent) => Add(bars);

    /// <inheritdoc />
    public double MaxPriceChangePercent { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        AddInternal(Doji.Increment(bar, _maxPriceChangeFraction));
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
    /// Clears the list and resets internal state so the instance can be reused.
    /// </summary>
    public override void Clear() => base.Clear();
}

public static partial class Doji
{
    /// <summary>
    /// Creates a buffer list for Doji candlestick pattern detection.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="maxPriceChangePercent">Maximum price change percent threshold</param>
    public static DojiList ToDojiList(
        this IReadOnlyList<IBar> bars,
        double maxPriceChangePercent = 0.1)
        => new(maxPriceChangePercent) { bars };
}
