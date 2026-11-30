namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Volatility Stop indicator.
/// </summary>
public static partial class VolatilityStop
{
    /// <summary>
    /// Returns the minimum number of source items required to produce a valid Volatility Stop result.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>Minimum warmup period count (lookbackPeriods + 1).</returns>
    public static int WarmupPeriod(int lookbackPeriods)
        => lookbackPeriods + 1;

    /// <summary>
    /// Removes the warmup periods and the further periods Volatility Stop needs for its values to converge.
    /// </summary>
    /// <param name="results">Volatility Stop results to evaluate.</param>
    /// <returns>Volatility Stop results with the warmup periods removed.</returns>
    public static IReadOnlyList<VolatilityStopResult> RemoveWarmupPeriods(
        this IReadOnlyList<VolatilityStopResult> results)
        => results.RemoveBeforeFirstValue(
            static x => x.Sar != null,
            static i => Math.Max(100, i));

    /// <summary>
    /// Validates the parameters for the Volatility Stop calculation.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the Average True Range.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the lookback periods are less than or equal to 1, or when the multiplier is less than or equal to 0.
    /// </exception>
    internal static void Validate(
        int lookbackPeriods,
        double multiplier)
    {
        if (lookbackPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 1 for Volatility Stop.");
        }

        if (multiplier <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(multiplier), multiplier,
                "ATR Multiplier must be greater than 0 for Volatility Stop.");
        }
    }

    /// <summary>
    /// Clears the values of a result that falls before or on the first stop, since its trend is a guess.
    /// </summary>
    /// <param name="r">Result to clear.</param>
    /// <returns>The result with only its timestamp.</returns>
    internal static VolatilityStopResult Unset(this VolatilityStopResult r)
        => r with {
            Sar = null,
            UpperBand = null,
            LowerBand = null,
            IsStop = null
        };
}
