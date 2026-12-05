namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Doji candlestick patterns.
/// </summary>
public static partial class Doji
{
    /// <summary>
    /// Evaluates one bar for a Doji.
    /// </summary>
    /// <param name="bar">Bar to evaluate.</param>
    /// <param name="maxPriceChangeFraction">Maximum price change, as a fraction rather than a percent.</param>
    /// <returns>The candle result for the bar.</returns>
    internal static CandleResult Increment(IBar bar, double maxPriceChangeFraction)
    {
        bool isMatch = bar.Open != 0
            && Math.Abs((double)(bar.Close / bar.Open) - 1d) <= maxPriceChangeFraction;

        return new CandleResult(
            timestamp: bar.Timestamp,
            bar: bar,
            match: isMatch ? Match.Neutral : Match.None,
            price: isMatch ? bar.Close : null);
    }

    /// <summary>
    /// Validates the maximum price change percentage for Doji candlestick patterns.
    /// </summary>
    /// <param name="maxPriceChangePercent">Maximum price change percentage to validate.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the max price change percent is less than 0 or greater than 0.5.
    /// </exception>
    internal static void Validate(
        double maxPriceChangePercent)
    {
        if (maxPriceChangePercent is < 0 or > 0.5)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPriceChangePercent), maxPriceChangePercent,
                "Maximum Percent Change must be between 0 and 0.5 for Doji (0% to 0.5%).");
        }
    }
}
