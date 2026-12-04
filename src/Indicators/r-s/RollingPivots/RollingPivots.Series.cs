namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Rolling Pivot Points indicator.
/// </summary>
public static partial class RollingPivots
{
    /// <summary>
    /// Converts a list of bars to a list of Rolling Pivot Points results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="windowPeriods">Number of periods in the rolling window.</param>
    /// <param name="offsetPeriods">Number of periods to offset the window.</param>
    /// <param name="pointType">Type of pivot point calculation to use.</param>
    /// <returns>A list of Rolling Pivot Points results.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars are null.</exception>
    public static IReadOnlyList<RollingPivotsResult> ToRollingPivots(
        this IReadOnlyList<IBar> bars,
        int windowPeriods = 20,
        int offsetPeriods = 0,
        PivotPointType pointType = PivotPointType.Standard)
    {
        ArgumentNullException.ThrowIfNull(bars);
        Validate(windowPeriods, offsetPeriods);

        int length = bars.Count;
        List<RollingPivotsResult> results = [with(length)];
        RollingPivotsState state = new(windowPeriods, offsetPeriods, pointType);

        for (int i = 0; i < length; i++)
        {
            IBar q = bars[i];
            results.Add(ToResult(q.Timestamp, state.Increment(i, q)));
        }

        return results;
    }
}
