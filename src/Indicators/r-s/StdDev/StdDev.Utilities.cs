namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Standard deviation (StdDev) calculations.
/// </summary>
public static partial class StdDev
{
    /// <summary>
    /// Validates the lookback periods parameter.
    /// </summary>
    /// <param name="lookbackPeriods">Number of lookback periods to validate.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are less than or equal to 1.</exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 1 for Standard deviation.");
        }
    }

    /// <summary>
    /// Adds a value to the window and calculates its standard deviation.
    /// </summary>
    /// <param name="window">Values of the lookback window, updated in place.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="timestamp">Timestamp of the period.</param>
    /// <param name="value">Current value.</param>
    /// <returns>Standard deviation result for the period.</returns>
    internal static StdDevResult Increment(
        Queue<double> window,
        int lookbackPeriods,
        DateTime timestamp,
        double value)
    {
        window.Update(lookbackPeriods, value);

        double mean = window.Average(lookbackPeriods);
        double stdDev = double.NaN;
        double zScore = double.NaN;

        if (window.Count == lookbackPeriods)
        {
            double sumSq = 0;
            foreach (double v in window)
            {
                sumSq += (v - mean) * (v - mean);
            }

            stdDev = Math.Sqrt(sumSq / lookbackPeriods);
            zScore = stdDev == 0 ? double.NaN : (value - mean) / stdDev;
        }

        return new StdDevResult(
            Timestamp: timestamp,
            StdDev: stdDev.NaN2Null(),
            Mean: mean.NaN2Null(),
            ZScore: zScore.NaN2Null());
    }
}
