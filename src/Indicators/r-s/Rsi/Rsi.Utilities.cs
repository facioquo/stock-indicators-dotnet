namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Relative Strength Index (RSI) calculations.
/// </summary>
public static partial class Rsi
{
    /// <summary>
    /// Removes the warmup periods and the further periods RSI needs for its values to converge.
    /// </summary>
    /// <param name="results">RSI results to evaluate.</param>
    /// <returns>RSI results with the warmup periods removed.</returns>
    public static IReadOnlyList<RsiResult> RemoveWarmupPeriods(
        this IReadOnlyList<RsiResult> results)
        => results.RemoveBeforeFirstValue(
            static x => x.Rsi != null,
            static i => 10 * i);

    /// <summary>
    /// Scores RSI from the average gain and loss.
    /// </summary>
    /// <param name="avgGain">Average gain.</param>
    /// <param name="avgLoss">Average loss.</param>
    /// <returns>RSI: 100 when there are gains and no losses, NaN when incalculable.</returns>
    internal static double Score(double avgGain, double avgLoss)
        => avgLoss > 0 ? 100 - (100 / (1 + (avgGain / avgLoss)))
         : avgGain > 0 ? 100
         : double.NaN;

    /// <summary>
    /// Advances the average gain and loss by one period, then scores RSI from them.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="gain">Gain of the period.</param>
    /// <param name="loss">Loss of the period.</param>
    /// <param name="avgGain">Average gain, updated in place.</param>
    /// <param name="avgLoss">Average loss, updated in place.</param>
    /// <param name="prevRsi">RSI of the prior period.</param>
    /// <returns>RSI, NaN when incalculable.</returns>
    internal static double Increment(
        int lookbackPeriods,
        double gain,
        double loss,
        ref double avgGain,
        ref double avgLoss,
        double prevRsi)
    {
        avgGain = Smma.Increment(lookbackPeriods, avgGain, gain);
        avgLoss = Smma.Increment(lookbackPeriods, avgLoss, loss);

        // without a gain or loss, both averages shrink by the same factor, so RSI holds;
        // scoring them again would move its last digits. One period has no prior average to shrink.
        return gain == 0 && loss == 0 && lookbackPeriods > 1
            ? prevRsi
            : Score(avgGain, avgLoss);
    }

    /// <summary>
    /// Validates the parameters for RSI calculations.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods to look back for the RSI calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are less than 1.</exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for RSI.");
        }
    }
}
