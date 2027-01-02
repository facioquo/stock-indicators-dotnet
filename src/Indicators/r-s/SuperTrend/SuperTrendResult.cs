namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents the result of a SuperTrend indicator calculation.
/// </summary>
/// <param name="Timestamp">Timestamp of the data point.</param>
/// <param name="SuperTrend">Value of the SuperTrend at this point.</param>
/// <param name="UpperBand">Upper band while the trend is bearish, otherwise null.</param>
/// <param name="LowerBand">Lower band while the trend is bullish, otherwise null. It can equal an unchanged close, because it is rounded to 15 digits.</param>
[Serializable]
public record SuperTrendResult
(
    DateTime Timestamp,
    decimal? SuperTrend,
    decimal? UpperBand,
    decimal? LowerBand
) : IReusable
{
    /// <inheritdoc/>
    [JsonIgnore]
    public double Value => SuperTrend.Null2NaN();
}
