namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Hammer candlestick pattern.
/// </summary>
public static partial class Hammer
{
    /// <summary>
    /// Validates the parameters for the Hammer calculation.
    /// </summary>
    /// <param name="minWickRatio">Minimum lower wick size, as a multiple of the body.</param>
    /// <param name="maxOppositeWickPercent">Maximum upper wick size, as a percent of total candle size.</param>
    /// <param name="trendPeriods">Number of periods in the EMA that sets the trend.</param>
    /// <param name="caller">Name of the calling pattern.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any parameter is out of range.</exception>
    internal static void Validate(
        double minWickRatio,
        double maxOppositeWickPercent,
        int trendPeriods,
        string caller = "Hammer")
    {
        if (minWickRatio is not (>= 2 and <= 5))
        {
            throw new ArgumentOutOfRangeException(
                nameof(minWickRatio), minWickRatio,
                $"Minimum Wick Ratio must be between 2 and 5 for {caller}.");
        }

        if (maxOppositeWickPercent is not (>= 0 and <= 20))
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxOppositeWickPercent), maxOppositeWickPercent,
                $"Maximum Opposite Wick Percent must be between 0 and 20 for {caller} (0% to 20%).");
        }

        if (trendPeriods < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(trendPeriods), trendPeriods,
                $"Trend periods must be greater than 1 for {caller}.");
        }
    }
}
