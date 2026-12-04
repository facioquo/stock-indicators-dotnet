namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Triple Exponential Moving Average (TEMA) indicator.
/// </summary>
public static partial class Tema
{
    /// <summary>
    /// Removes the warmup periods and the further periods TEMA needs for its values to converge.
    /// </summary>
    /// <param name="results">TEMA results to evaluate.</param>
    /// <returns>TEMA results with the warmup periods removed.</returns>
    public static IReadOnlyList<TemaResult> RemoveWarmupPeriods(
        this IReadOnlyList<TemaResult> results)
        => results.RemoveBeforeFirstValue(
            static x => x.Tema != null,
            static i => (3 * i) + 103);

    /// <summary>
    /// Calculates TEMA from its three EMA layers.
    /// </summary>
    /// <param name="ema1">EMA of price.</param>
    /// <param name="ema2">EMA of the first EMA.</param>
    /// <param name="ema3">EMA of the second EMA.</param>
    /// <returns>TEMA value.</returns>
    internal static double Calculate(double ema1, double ema2, double ema3)
        => (3 * ema1) - (3 * ema2) + ema3;

    /// <summary>
    /// Validates the parameters for TEMA calculation.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the lookback.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is out of range.</exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for TEMA.");
        }
    }
}
