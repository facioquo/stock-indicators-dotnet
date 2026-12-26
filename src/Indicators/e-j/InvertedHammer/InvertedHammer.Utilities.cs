namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Inverted Hammer candlestick pattern.
/// </summary>
public static partial class InvertedHammer
{
    /// <summary>
    /// Validates the parameters for the Inverted Hammer calculation.
    /// </summary>
    /// <param name="minWickRatio">Minimum upper wick size, as a multiple of the body.</param>
    /// <param name="maxOppositeWickPercent">Maximum lower wick size, as a percent of total candle size.</param>
    /// <param name="trendPeriods">Number of periods in the EMA that sets the trend.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any parameter is out of range.</exception>
    internal static void Validate(
        double minWickRatio,
        double maxOppositeWickPercent,
        int trendPeriods)
        => Hammer.Validate(minWickRatio, maxOppositeWickPercent, trendPeriods, "Inverted Hammer");
}
