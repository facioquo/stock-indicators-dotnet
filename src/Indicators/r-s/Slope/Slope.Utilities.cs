namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Defines the interface for Slope calculations.
/// </summary>
public interface ISlope
{
    /// <summary>
    /// Gets the number of periods to look back.
    /// </summary>
    int LookbackPeriods { get; }
}

/// <summary>
/// Provides utility methods for Slope and linear regression calculations.
/// </summary>
public static partial class Slope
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
                "Lookback periods must be greater than 1 for Slope/Linear regression.");
        }
    }

    /// <summary>
    /// Calculates the least squares statistics of a full window.
    /// </summary>
    /// <param name="window">Newest <paramref name="lookbackPeriods"/> values, oldest first.</param>
    /// <param name="lookbackPeriods">Number of periods in the window.</param>
    /// <param name="index">Position of the newest value, counting from the first value.</param>
    /// <returns>Slope, intercept, standard deviation, and R-squared, each NaN when incalculable.</returns>
    /// <remarks>
    /// Keeps the two-pass deviation form: the running-sums identity
    /// <c>sumSqY = Σy² − (Σy)²/n</c> cancels catastrophically when <c>Yi ≈ avgY</c>
    /// and drifts from the static series.
    /// </remarks>
    internal static (double slope, double intercept, double stdDev, double rSquared) Increment(
        RollingWindow<double> window,
        int lookbackPeriods,
        long index)
    {
        // X values are the 1-based positions of the window, as in the static series
        double firstX = index - lookbackPeriods + 2d;
        double sumX = (lookbackPeriods * firstX) + (lookbackPeriods * (lookbackPeriods - 1) / 2.0);
        double avgX = sumX / lookbackPeriods;

        double sumY = 0;
        foreach (double value in window)
        {
            sumY += value;
        }

        ReadOnlySpan<double> values = window.Span;
        double avgY = Numerical.AreEqual(values) ? values[0] : sumY / lookbackPeriods;

        double sumSqX = 0;
        double sumSqY = 0;
        double sumSqXy = 0;
        double x = firstX;

        foreach (double value in window)
        {
            double devX = x - avgX;
            double devY = value - avgY;

            sumSqX += devX * devX;
            sumSqY += devY * devY;
            sumSqXy += devX * devY;
            x++;
        }

        double slope = sumSqXy / sumSqX;
        double intercept = avgY - (slope * avgX);

        double stdDevX = Math.Sqrt(sumSqX / lookbackPeriods);
        double stdDevY = Math.Sqrt(sumSqY / lookbackPeriods);

        double rSquared = double.NaN;

        if (stdDevX * stdDevY != 0)
        {
            double arrr = sumSqXy / (stdDevX * stdDevY) / lookbackPeriods;
            rSquared = arrr * arrr;
        }

        return (slope, intercept, stdDevY, rSquared);
    }
}
