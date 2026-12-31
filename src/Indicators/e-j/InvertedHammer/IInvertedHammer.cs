namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Interface for Inverted Hammer candlestick pattern streaming and buffered list.
/// </summary>
public interface IInvertedHammer
{
    /// <summary>
    /// Gets the minimum upper wick size, as a multiple of the body.
    /// </summary>
    double MinWickRatio { get; }

    /// <summary>
    /// Gets the maximum lower wick size, as a percent of total candle size.
    /// </summary>
    double MaxOppositeWickPercent { get; }

    /// <summary>
    /// Gets the number of periods in the EMA that sets the trend.
    /// </summary>
    int TrendPeriods { get; }
}
