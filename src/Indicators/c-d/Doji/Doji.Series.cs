namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for identifying Doji candlestick patterns in a series of bars.
/// </summary>
public static partial class Doji
{
    /// <summary>
    /// Doji is a single candlestick pattern where open and close price
    /// are virtually identical, representing market indecision.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="maxPriceChangePercent">
    /// Optional. Maximum absolute percent difference in open and close price.
    /// </param>
    /// <returns>Time series of Doji values.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Invalid parameter value provided.
    /// </exception>
    public static IReadOnlyList<CandleResult> ToDoji(
        this IReadOnlyList<IBar> bars,
        double maxPriceChangePercent = 0.1)
    {
        ArgumentNullException.ThrowIfNull(bars);
        Validate(maxPriceChangePercent);

        int length = bars.Count;
        List<CandleResult> results = [with(length)];

        double maxPriceChangeFraction = maxPriceChangePercent / 100;

        for (int i = 0; i < length; i++)
        {
            results.Add(Increment(bars[i], maxPriceChangeFraction));
        }

        return results;
    }
}
