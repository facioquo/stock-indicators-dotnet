namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Marubozu candlestick pattern.
/// </summary>
public static partial class Marubozu
{
    /// <summary>
    /// Evaluates one bar for a Marubozu.
    /// </summary>
    /// <param name="bar">Bar to evaluate.</param>
    /// <param name="minBodyFraction">Minimum body size, as a fraction rather than a percent.</param>
    /// <returns>The candle result for the bar.</returns>
    internal static CandleResult Increment(IBar bar, double minBodyFraction)
    {
        CandleProperties candle = bar.ToCandle();

        // BodyPct is 1 for a bar with no range, which has no body or direction
        bool isMatch = candle.Size != 0 && candle.BodyPct >= minBodyFraction;

        return new CandleResult(
            timestamp: bar.Timestamp,
            candle: candle,
            match: !isMatch ? Match.None : candle.IsBullish ? Match.BullSignal : Match.BearSignal,
            price: isMatch ? bar.Close : null);
    }

    /// <summary>
    /// Validates the parameters for the Marubozu calculation.
    /// </summary>
    /// <param name="minBodyPercent">Minimum body percentage to qualify as a Marubozu.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the minimum body percentage is greater than 100 or less than 80.
    /// </exception>
    internal static void Validate(
        double minBodyPercent)
    {
        if (minBodyPercent > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minBodyPercent), minBodyPercent,
                "Minimum Body Percent must be less than 100 " +
                "for Marubozu (<=100%).");
        }

        if (minBodyPercent < 80)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minBodyPercent), minBodyPercent,
                "Minimum Body Percent must at least 80 (80%) " +
                "for Marubozu and is usually greater than 90 (90%).");
        }
    }
}
