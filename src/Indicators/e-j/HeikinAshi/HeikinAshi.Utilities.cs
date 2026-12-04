namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Heikin-Ashi calculations.
/// </summary>
public static partial class HeikinAshi
{
    /// <summary>
    /// Transforms one bar from the prior Heikin-Ashi open and close.
    /// </summary>
    /// <param name="bar">Bar to transform.</param>
    /// <param name="prevOpen">Prior Heikin-Ashi open, or the bar's own open for the first bar.</param>
    /// <param name="prevClose">Prior Heikin-Ashi close, or the bar's own close for the first bar.</param>
    /// <returns>The Heikin-Ashi bar.</returns>
    internal static HeikinAshiResult Increment(IBar bar, decimal prevOpen, decimal prevClose)
    {
        decimal close = (bar.Open + bar.High + bar.Low + bar.Close) / 4;
        decimal open = (prevOpen + prevClose) / 2;

        return new HeikinAshiResult(
            Timestamp: bar.Timestamp,
            Open: open,
            High: Math.Max(bar.High, Math.Max(open, close)),
            Low: Math.Min(bar.Low, Math.Min(open, close)),
            Close: close,
            Volume: bar.Volume);
    }
}
