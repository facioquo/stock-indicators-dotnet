namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Rate of Change with Bands (RocWb) calculations.
/// </summary>
public static partial class RocWb
{
    /// <summary>
    /// Removes the warmup periods and the further periods ROC with Bands needs for its values to converge.
    /// </summary>
    /// <param name="results">ROC with Bands results to evaluate.</param>
    /// <returns>ROC with Bands results with the warmup periods removed.</returns>
    public static IReadOnlyList<RocWbResult> RemoveWarmupPeriods(
        this IReadOnlyList<RocWbResult> results)
        => results.RemoveBeforeFirstValue(
            static x => x.RocEma != null,
            static i => i + 101);

    /// <summary>
    /// Advances the ROC EMA and RMS deviation by one period. Both windows
    /// hold NaN ROC values too, so a NaN gap gives NaN until it clears and
    /// the EMA then re-initializes as an SMA, as in the static series.
    /// </summary>
    /// <param name="emaBuffer">Rolling window of the latest ROC values.</param>
    /// <param name="sqBuffer">Rolling window of the latest squared ROC values.</param>
    /// <param name="prevEma">Prior ROC EMA, or NaN at the start or after a gap; updated.</param>
    /// <param name="roc">ROC value for this period, or NaN.</param>
    /// <param name="k">EMA smoothing factor.</param>
    /// <param name="emaPeriods">Quantity of periods for EMA smoothing.</param>
    /// <param name="stdDevPeriods">Quantity of periods for the deviation bands.</param>
    /// <returns>The ROC EMA and the RMS deviation, each NaN while incalculable.</returns>
    internal static (double rocEma, double rocDev) Increment(
        Queue<double> emaBuffer,
        Queue<double> sqBuffer,
        ref double prevEma,
        double roc,
        double k,
        int emaPeriods,
        int stdDevPeriods)
    {
        emaBuffer.Update(emaPeriods, roc);
        sqBuffer.Update(stdDevPeriods, roc * roc);

        prevEma = double.IsNaN(prevEma)
            ? emaBuffer.Average(emaPeriods)
            : Ema.Increment(k, prevEma, roc);

        return (prevEma, Math.Sqrt(sqBuffer.Average(stdDevPeriods)));
    }

    /// <summary>
    /// Validates the parameters for RocWb calculations.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="emaPeriods">Number of periods for the exponential moving average calculation.</param>
    /// <param name="stdDevPeriods">Number of periods for the standard deviation calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are out of range.</exception>
    internal static void Validate(
        int lookbackPeriods,
        int emaPeriods,
        int stdDevPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for ROC with Bands.");
        }

        if (emaPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(emaPeriods), emaPeriods,
                "EMA periods must be greater than 0 for ROC.");
        }

        if (stdDevPeriods <= 0 || stdDevPeriods > lookbackPeriods)
        {
            throw new ArgumentOutOfRangeException(nameof(stdDevPeriods), stdDevPeriods,
                "Standard deviation periods must be greater than 0 and less than lookback period for ROC with Bands.");
        }
    }
}
