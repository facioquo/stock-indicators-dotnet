namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Fisher Transform calculations.
/// </summary>
public static partial class FisherTransform
{
    /// <summary>
    /// Advances the price transform and Fisher value by one period. A NaN
    /// in the lookback window gives NaN, and the next period after a NaN
    /// re-initializes, as the first period does.
    /// </summary>
    /// <param name="value">Current price value.</param>
    /// <param name="minPrice">Lowest price in the lookback window, or NaN.</param>
    /// <param name="maxPrice">Highest price in the lookback window, or NaN.</param>
    /// <param name="prevXv">Prior price transform value.</param>
    /// <param name="prevFisher">Prior Fisher value, or NaN at the start or after a gap.</param>
    /// <returns>The price transform value and the Fisher value.</returns>
    internal static (double xv, double fisher) Increment(
        double value,
        double minPrice,
        double maxPrice,
        double prevXv,
        double prevFisher)
    {
        bool restart = double.IsNaN(prevFisher);

        double xv = maxPrice - minPrice != 0
            ? (0.33 * 2 * (((value - minPrice) / (maxPrice - minPrice)) - 0.5))
                  + (0.67 * (restart ? 0 : prevXv))
            : 0d;

        // limit xv to prevent log issues
        xv = xv > 0.99 ? 0.999 : xv;
        xv = xv < -0.99 ? -0.999 : xv;

        return (xv, DeMath.Atanh(xv) + (0.5d * (restart ? 0 : prevFisher)));
    }

    /// <summary>
    /// Validates the lookback periods for Fisher Transform calculations.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the lookback periods are less than or equal to 0.
    /// </exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for Fisher Transform.");
        }
    }
}
