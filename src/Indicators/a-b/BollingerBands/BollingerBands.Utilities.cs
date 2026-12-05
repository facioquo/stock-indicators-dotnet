namespace FacioQuo.Stock.Indicators;

public static partial class BollingerBands
{
    // remove recommended periods
    /// <summary>
    /// Removes the leading Bollinger Bands results that have no calculated value.
    /// </summary>
    /// <param name="results">Bollinger Bands results to evaluate.</param>
    /// <returns>Bollinger Bands results with the warmup periods removed.</returns>
    public static IReadOnlyList<BollingerBandsResult> RemoveWarmupPeriods(
        this IReadOnlyList<BollingerBandsResult> results)
        => results.RemoveBeforeFirstValue(static x => x.Width != null);

    /// <summary>
    /// Bollinger Bands calculation for streaming scenarios.
    /// </summary>
    /// <param name="source">List of chainable values.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="standardDeviations">Number of standard deviations for bands.</param>
    /// <param name="endIndex">Index position to evaluate.</param>
    /// <typeparam name="T">IReusable (chainable) type.</typeparam>
    /// <returns>Bollinger Bands result or null result when insufficient data.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is out of the valid range</exception>
    internal static BollingerBandsResult Increment<T>(
        IReadOnlyList<T> source,
        int lookbackPeriods,
        double standardDeviations,
        int endIndex)
        where T : IReusable
    {
        ArgumentNullException.ThrowIfNull(source);

        if ((uint)endIndex >= (uint)source.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(endIndex), endIndex,
                "End index must refer to an existing element in the source cache.");
        }

        DateTime timestamp = source[endIndex].Timestamp;

        if (endIndex < lookbackPeriods - 1)
        {
            return new BollingerBandsResult(timestamp);
        }

        // Calculate SMA
        double sum = 0;
        for (int i = endIndex - lookbackPeriods + 1; i <= endIndex; i++)
        {
            sum += source[i].Value;
        }

        double sma = sum / lookbackPeriods;

        // Calculate standard deviation
        double sumSquaredDiff = 0;
        for (int i = endIndex - lookbackPeriods + 1; i <= endIndex; i++)
        {
            double diff = source[i].Value - sma;
            sumSquaredDiff += diff * diff;
        }

        double stdDev = Math.Sqrt(sumSquaredDiff / lookbackPeriods);

        return ToResult(
            timestamp, source[endIndex].Value, sma, stdDev, standardDeviations);
    }

    /// <summary>
    /// Builds a result from the window's mean and standard deviation, or an
    /// empty result when either is NaN from a NaN value in the window.
    /// </summary>
    /// <param name="timestamp">Timestamp of the evaluated value.</param>
    /// <param name="value">Evaluated (most recent) value.</param>
    /// <param name="sma">Mean of the lookback window.</param>
    /// <param name="stdDev">Population standard deviation of the lookback window.</param>
    /// <param name="standardDeviations">Number of standard deviations for bands.</param>
    /// <returns>Bollinger Bands result.</returns>
    internal static BollingerBandsResult ToResult(
        DateTime timestamp,
        double value,
        double sma,
        double stdDev,
        double standardDeviations)
    {
        if (double.IsNaN(sma) || double.IsNaN(stdDev))
        {
            return new BollingerBandsResult(timestamp);
        }

        double upperBand = sma + (standardDeviations * stdDev);
        double lowerBand = sma - (standardDeviations * stdDev);

        return new BollingerBandsResult(
            Timestamp: timestamp,
            Sma: sma,
            UpperBand: upperBand,
            LowerBand: lowerBand,
            PercentB: upperBand == lowerBand ? null
                : (value - lowerBand) / (upperBand - lowerBand),
            ZScore: stdDev == 0 ? null : (value - sma) / stdDev,
            Width: sma == 0 ? null : (upperBand - lowerBand) / sma);
    }

    /// <summary>
    /// parameter validation
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="standardDeviations">Number of standard deviations</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is out of the valid range</exception>
    internal static void Validate(
        int lookbackPeriods,
        double standardDeviations)
    {
        // check parameter arguments
        if (lookbackPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 1 for Bollinger Bands.");
        }

        if (standardDeviations <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(standardDeviations), standardDeviations,
                "Standard Deviations must be greater than 0 for Bollinger Bands.");
        }
    }
}
