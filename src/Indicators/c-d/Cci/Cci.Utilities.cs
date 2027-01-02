namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the CCI (Commodity Channel Index) indicator.
/// </summary>
public static partial class Cci
{
    /// <summary>
    /// Validates the parameters for the CCI calculation.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are less than or equal to 0.</exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for Commodity Channel Index.");
        }
    }

    /// <summary>
    /// Adds a bar's typical price to the window and calculates the CCI.
    /// </summary>
    /// <param name="window">Typical prices of the lookback window, updated in place.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>CCI, NaN while incalculable.</returns>
    internal static double Increment(
        RollingWindow<double> window,
        int lookbackPeriods,
        double high,
        double low,
        double close)
    {
        double tp = (high + low + close) / 3d;
        window.Add(tp);

        if (window.Count < lookbackPeriods || Numerical.AreEqual(window.Span))
        {
            return double.NaN;
        }

        double avgTp = 0;
        foreach (double value in window)
        {
            avgTp += value;
        }

        avgTp /= lookbackPeriods;

        double avgDv = 0;
        foreach (double value in window)
        {
            avgDv += Math.Abs(avgTp - value);
        }

        avgDv /= lookbackPeriods;

        return avgDv == 0 ? double.NaN
            : (tp - avgTp) / (0.015 * avgDv);
    }
}
