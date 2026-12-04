namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Kaufman's Adaptive Moving Average (KAMA) calculations.
/// </summary>
public static partial class Kama
{
    /// <summary>
    /// Advances KAMA by one period from the window's change and volatility.
    /// </summary>
    /// <param name="scFast">Fast smoothing constant.</param>
    /// <param name="scSlow">Slow smoothing constant.</param>
    /// <param name="prevKama">KAMA for the prior period.</param>
    /// <param name="value">Value for the period.</param>
    /// <param name="change">Absolute change over the efficiency ratio window.</param>
    /// <param name="sumPv">Sum of absolute period-to-period changes in the window.</param>
    /// <returns>Efficiency ratio and KAMA for the period.</returns>
    internal static (double er, double kama) Increment(
        double scFast,
        double scSlow,
        double prevKama,
        double value,
        double change,
        double sumPv)
    {
        // flatline
        if (sumPv == 0)
        {
            return (0, value);
        }

        double er = change / sumPv;
        double sc = (er * (scFast - scSlow)) + scSlow;  // squared later

        return (er, prevKama + (sc * sc * (value - prevKama)));
    }

    /// <summary>
    /// Removes the warmup periods and the further periods KAMA needs for its values to converge.
    /// </summary>
    /// <param name="results">KAMA results to evaluate.</param>
    /// <returns>KAMA results with the warmup periods removed.</returns>
    public static IReadOnlyList<KamaResult> RemoveWarmupPeriods(
        this IReadOnlyList<KamaResult> results)
        => results.RemoveBeforeFirstValue(
            static x => x.Er != null,
            static i => Math.Max(i + 100, 10 * i));

    /// <summary>
    /// Validates the parameters for the KAMA calculation.
    /// </summary>
    /// <param name="erPeriods">Number of periods for the Efficiency Ratio (ER).</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when any of the parameters are out of their valid range.
    /// </exception>
    internal static void Validate(
        int erPeriods,
        int fastPeriods,
        int slowPeriods)
    {
        // check parameter arguments
        if (erPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(erPeriods), erPeriods,
                "Efficiency Ratio periods must be greater than 0 for KAMA.");
        }

        if (fastPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fastPeriods), fastPeriods,
                "Fast EMA periods must be greater than 0 for KAMA.");
        }

        if (slowPeriods <= fastPeriods)
        {
            throw new ArgumentOutOfRangeException(nameof(slowPeriods), slowPeriods,
                "Slow EMA periods must be greater than Fast EMA period for KAMA.");
        }
    }
}
