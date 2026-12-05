namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Rolling Pivot Points calculations.
/// </summary>
public static partial class RollingPivots
{
    /// <summary>
    /// Returns the minimum number of source items required to produce a valid Rolling Pivot result
    /// (equivalent to windowPeriods + offsetPeriods, the item count before the first non-null result).
    /// </summary>
    /// <param name="windowPeriods">Number of periods in the rolling window.</param>
    /// <param name="offsetPeriods">Number of periods to offset the window.</param>
    /// <returns>Minimum warmup period count.</returns>
    public static int WarmupPeriod(
        int windowPeriods,
        int offsetPeriods)
        => windowPeriods + offsetPeriods;

    /// <summary>
    /// Builds a result from a window's levels.
    /// </summary>
    /// <param name="timestamp">Timestamp of the result.</param>
    /// <param name="wp">Pivot levels, or null during warmup.</param>
    /// <returns>The rolling pivots result.</returns>
    internal static RollingPivotsResult ToResult(DateTime timestamp, WindowPoint? wp)
        => wp is null
        ? new RollingPivotsResult { Timestamp = timestamp }
        : new RollingPivotsResult {
            Timestamp = timestamp,
            PP = wp.PP,
            S1 = wp.S1,
            S2 = wp.S2,
            S3 = wp.S3,
            S4 = wp.S4,
            R1 = wp.R1,
            R2 = wp.R2,
            R3 = wp.R3,
            R4 = wp.R4
        };

    /// <summary>
    /// Validates the parameters for Rolling Pivots calculations.
    /// </summary>
    /// <param name="windowPeriods">Number of periods in the rolling window.</param>
    /// <param name="offsetPeriods">Number of periods to offset the window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are out of range.</exception>
    internal static void Validate(
        int windowPeriods,
        int offsetPeriods)
    {
        if (windowPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(windowPeriods), windowPeriods,
                "Window periods must be greater than 0 for Rolling Pivot Points.");
        }

        if (offsetPeriods < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offsetPeriods), offsetPeriods,
                "Offset periods must be greater than or equal to 0 for Rolling Pivot Points.");
        }
    }
}
