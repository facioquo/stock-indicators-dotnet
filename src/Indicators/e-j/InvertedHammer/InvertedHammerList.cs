namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Inverted Hammer candlestick pattern from incremental bars.
/// </summary>
public class InvertedHammerList : BufferList<CandleResult>, IIncrementFromBar, IInvertedHammer
{
    private readonly HammerState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="InvertedHammerList"/> class.
    /// </summary>
    /// <param name="minWickRatio">Minimum upper wick size, as a multiple of the body. Default is 2.</param>
    /// <param name="maxOppositeWickPercent">Maximum lower wick size, as a percent of total candle size. Default is 10.</param>
    /// <param name="trendPeriods">Number of periods in the EMA that sets the trend. Default is 10.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any parameter is out of range.</exception>
    public InvertedHammerList(
        double minWickRatio = 2,
        double maxOppositeWickPercent = 10,
        int trendPeriods = 10)
    {
        InvertedHammer.Validate(minWickRatio, maxOppositeWickPercent, trendPeriods);
        MinWickRatio = minWickRatio;
        MaxOppositeWickPercent = maxOppositeWickPercent;
        TrendPeriods = trendPeriods;

        _state = new HammerState(minWickRatio, maxOppositeWickPercent, trendPeriods, inverted: true);

        Name = $"INVERTED-HAMMER({minWickRatio},{maxOppositeWickPercent},{trendPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InvertedHammerList"/> class with initial bars.
    /// </summary>
    /// <param name="minWickRatio">Minimum upper wick size, as a multiple of the body.</param>
    /// <param name="maxOppositeWickPercent">Maximum lower wick size, as a percent of total candle size.</param>
    /// <param name="trendPeriods">Number of periods in the EMA that sets the trend.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="OverflowException">Thrown when a bar's body, multiplied by the minimum wick ratio to test its shape, is outside the <see cref="decimal"/> range.</exception>
    public InvertedHammerList(
        double minWickRatio,
        double maxOppositeWickPercent,
        int trendPeriods,
        IReadOnlyList<IBar> bars)
        : this(minWickRatio, maxOppositeWickPercent, trendPeriods) => Add(bars);

    /// <inheritdoc />
    public double MinWickRatio { get; }

    /// <inheritdoc />
    public double MaxOppositeWickPercent { get; }

    /// <inheritdoc />
    public int TrendPeriods { get; }

    /// <inheritdoc />
    /// <exception cref="OverflowException">Thrown when the bar's body, multiplied by the minimum wick ratio to test its shape, is outside the <see cref="decimal"/> range.</exception>
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        AddInternal(_state.Increment(bar, Count > 0 ? this[^1] : null));
    }

    /// <inheritdoc />
    /// <exception cref="OverflowException">Thrown when a bar's body, multiplied by the minimum wick ratio to test its shape, is outside the <see cref="decimal"/> range.</exception>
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
        _state.Reset();
    }
}

public static partial class InvertedHammer
{
    /// <summary>
    /// Creates a buffer list for Inverted Hammer candlestick pattern detection.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="minWickRatio">Minimum upper wick size, as a multiple of the body. Default is 2.</param>
    /// <param name="maxOppositeWickPercent">Maximum lower wick size, as a percent of total candle size. Default is 10.</param>
    /// <param name="trendPeriods">Number of periods in the EMA that sets the trend. Default is 10.</param>
    /// <returns>An Inverted Hammer list holding a result for each bar.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any parameter is out of range.</exception>
    /// <exception cref="OverflowException">Thrown when a bar's body, multiplied by the minimum wick ratio to test its shape, is outside the <see cref="decimal"/> range.</exception>
    public static InvertedHammerList ToInvertedHammerList(
        this IReadOnlyList<IBar> bars,
        double minWickRatio = 2,
        double maxOppositeWickPercent = 10,
        int trendPeriods = 10)
        => new(minWickRatio, maxOppositeWickPercent, trendPeriods) { bars };
}
