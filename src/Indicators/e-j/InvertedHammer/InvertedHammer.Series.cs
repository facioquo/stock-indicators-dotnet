namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for identifying Inverted Hammer candlestick patterns in a series of bars.
/// </summary>
public static partial class InvertedHammer
{
    /// <summary>
    /// Inverted Hammer is a single candlestick pattern with a small body at the
    /// bottom of its range and a long upper wick. It is bullish in a downtrend
    /// and bearish in an uptrend, where it is also known as a Shooting Star.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="minWickRatio">Minimum upper wick size, as a multiple of the body. Default is 2.</param>
    /// <param name="maxOppositeWickPercent">Maximum lower wick size, as a percent of total candle size. Default is 10.</param>
    /// <param name="trendPeriods">Number of periods in the EMA that sets the trend. Default is 10.</param>
    /// <returns>A list of <see cref="CandleResult"/> indicating the presence of Inverted Hammer patterns.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any parameter is out of range.</exception>
    /// <exception cref="OverflowException">Thrown when a bar's body, multiplied by the minimum wick ratio to test its shape, is outside the <see cref="decimal"/> range.</exception>
    public static IReadOnlyList<CandleResult> ToInvertedHammer(
        this IReadOnlyList<IBar> bars,
        double minWickRatio = 2,
        double maxOppositeWickPercent = 10,
        int trendPeriods = 10)
    {
        ArgumentNullException.ThrowIfNull(bars);
        Validate(minWickRatio, maxOppositeWickPercent, trendPeriods);

        int length = bars.Count;
        List<CandleResult> results = [with(length)];

        HammerState state = new(minWickRatio, maxOppositeWickPercent, trendPeriods, inverted: true);
        CandleResult? prior = null;

        for (int i = 0; i < length; i++)
        {
            prior = state.Increment(bars[i], prior);
            results.Add(prior);
        }

        return results;
    }
}
