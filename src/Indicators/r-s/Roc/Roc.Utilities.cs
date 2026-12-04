namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Rate of Change (ROC) calculations.
/// </summary>
public static partial class Roc
{
    /// <summary>
    /// Validates the parameters for ROC calculations.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods to look back for the ROC calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are less than or equal to 0.</exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for ROC.");
        }
    }

    /// <summary>
    /// Calculates momentum and rate of change from the value one lookback back.
    /// </summary>
    /// <param name="timestamp">Timestamp of the period.</param>
    /// <param name="value">Current value.</param>
    /// <param name="backValue">Value one lookback back, NaN during warmup.</param>
    /// <returns>ROC result for the period.</returns>
    internal static RocResult Increment(DateTime timestamp, double value, double backValue)
    {
        double momentum = value - backValue;

        double roc = backValue == 0
            ? double.NaN
            : 100d * momentum / backValue;

        return new RocResult(
            Timestamp: timestamp,
            Momentum: momentum.NaN2Null(),
            Roc: roc.NaN2Null());
    }
}
