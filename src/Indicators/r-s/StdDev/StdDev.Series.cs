namespace FacioQuo.Stock.Indicators;

/// <summary>
/// standard deviation on a series of data indicator.
/// </summary>
public static partial class StdDev
{
    /// <summary>
    /// Calculates the standard deviation for a series of data.
    /// </summary>
    /// <param name="source">Source data series.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A list of StdDevResult containing the standard deviation, mean, and Z-score for each data point.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when lookbackPeriods is less than 1.</exception>
    public static IReadOnlyList<StdDevResult> ToStdDev(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 14)
    {
        ArgumentNullException.ThrowIfNull(source);
        Validate(lookbackPeriods);

        int length = source.Count;
        List<StdDevResult> results = [with(length)];
        RollingWindow<double> window = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            IReusable s = source[i];
            results.Add(Increment(window, lookbackPeriods, s.Timestamp, s.Value));
        }

        return results;
    }
}
