namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Hurst Exponent calculations.
/// </summary>
public static partial class Hurst
{
    /// <summary>
    /// Validates the lookback periods for Hurst Exponent calculations.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the lookback periods are less than 20.
    /// </exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods < 20)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be at least 20 for Hurst Exponent.");
        }
    }

    /// <summary>
    /// Calculates the Hurst exponents of the newest window of values.
    /// </summary>
    /// <param name="window">Newest values, oldest first; full at <c>returns.Length + 1</c> values.</param>
    /// <param name="returns">Reusable buffer for the window's log returns, one per lookback period.</param>
    /// <param name="alCorrections">Anis-Lloyd corrections from <see cref="PrecomputeAlCorrections(int)"/>.</param>
    /// <returns>Raw and Anis-Lloyd corrected exponents, NaN until the window is full.</returns>
    internal static (double h, double hAl) Increment(
        Queue<double> window,
        double[] returns,
        double[] alCorrections)
    {
        if (window.Count <= returns.Length)
        {
            return (double.NaN, double.NaN);
        }

        int x = -1;
        double l = double.NaN;

        foreach (double value in window)
        {
            // log returns require strictly positive prices on both ends
            if (x >= 0)
            {
                returns[x] = (l > 0 && value > 0) ? DeMath.Log(value / l) : double.NaN;
            }

            l = value;
            x++;
        }

        return CalcHurstWindow(returns, alCorrections);
    }
}
