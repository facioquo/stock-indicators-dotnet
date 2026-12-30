namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for SMA Analysis calculations.
/// </summary>
public static partial class SmaAnalysis
{
    /// <summary>
    /// Calculates the SMA and its error metrics over a rolling window.
    /// </summary>
    /// <param name="timestamp">Timestamp of the period.</param>
    /// <param name="buffer">Rolling window of the most recent values.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>SMA Analysis result, empty until the window is full.</returns>
    internal static SmaAnalysisResult Increment(
        DateTime timestamp,
        RollingWindow<double> buffer,
        int lookbackPeriods)
    {
        double sma = buffer.Average(lookbackPeriods);

        if (double.IsNaN(sma))
        {
            return new SmaAnalysisResult(Timestamp: timestamp);
        }

        double sumMad = 0;
        double sumMse = 0;
        double sumMape = 0;

        foreach (double val in buffer)
        {
            double diff = val - sma;
            sumMad += Math.Abs(diff);
            sumMse += diff * diff;
            sumMape += val == 0 ? double.NaN : Math.Abs(diff) / val;
        }

        return new SmaAnalysisResult(
            Timestamp: timestamp,
            Sma: sma,
            Mad: (sumMad / lookbackPeriods).NaN2Null(),
            Mse: (sumMse / lookbackPeriods).NaN2Null(),
            Mape: (sumMape / lookbackPeriods).NaN2Null());
    }
}
