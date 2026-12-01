namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the CMO (Chande Momentum Oscillator) indicator.
/// </summary>
public static partial class Cmo
{
    /// <summary>
    /// Validates the parameters for the CMO calculation.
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
                "Lookback periods must be greater than 0 for CMO.");
        }
    }

    /// <summary>
    /// Adds a price change to the window and calculates the CMO.
    /// </summary>
    /// <param name="changes">Price changes of the lookback window, updated in place.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="change">Change from the prior value.</param>
    /// <returns>CMO, NaN while incalculable.</returns>
    internal static double Increment(Queue<double> changes, int lookbackPeriods, double change)
    {
        changes.Update(lookbackPeriods, change);

        if (changes.Count < lookbackPeriods)
        {
            return double.NaN;
        }

        double sH = 0;
        double sL = 0;

        foreach (double c in changes)
        {
            if (double.IsNaN(c))
            {
                return double.NaN;
            }

            if (c > 0)
            {
                sH += Math.Abs(c);
            }
            else
            {
                sL += Math.Abs(c);
            }
        }

        return sH + sL != 0
            ? 100 * (sH - sL) / (sH + sL)
            : 0d;
    }
}
