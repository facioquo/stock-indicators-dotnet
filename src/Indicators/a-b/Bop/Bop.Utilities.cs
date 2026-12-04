namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the BOP (Balance of Power) indicator.
/// </summary>
public static partial class Bop
{
    /// <summary>
    /// Validates the parameters for the BOP calculation.
    /// </summary>
    /// <param name="smoothPeriods">Number of smoothing periods for the BOP calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the smoothing periods are less than or equal to 0.</exception>
    internal static void Validate(
        int smoothPeriods)
    {
        // check parameter arguments
        if (smoothPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(smoothPeriods), smoothPeriods,
                "Smoothing periods must be greater than 0 for BOP.");
        }
    }

    /// <summary>
    /// Calculates the unsmoothed Balance of Power for one bar.
    /// </summary>
    /// <param name="open">Open price.</param>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>Raw BOP, NaN when the bar has no range.</returns>
    internal static double Raw(double open, double high, double low, double close)
    {
        double range = high - low;
        return range != 0 ? (close - open) / range : double.NaN;
    }
}
