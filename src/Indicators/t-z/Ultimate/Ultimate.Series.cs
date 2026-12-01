namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Ultimate Oscillator indicator.
/// </summary>
public static partial class Ultimate
{
    /// <summary>
    /// Calculates the Ultimate Oscillator for a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="shortPeriods">Number of short lookback periods.</param>
    /// <param name="middlePeriods">Number of middle lookback periods.</param>
    /// <param name="longPeriods">Number of long lookback periods.</param>
    /// <returns>A list of UltimateResult containing the Ultimate Oscillator values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="bars"/> is null.</exception>
    public static IReadOnlyList<UltimateResult> ToUltimate(
        this IReadOnlyList<IBar> bars,
        int shortPeriods = 7,
        int middlePeriods = 14,
        int longPeriods = 28)
        => bars
            .ToBarDList()
            .CalcUltimate(shortPeriods, middlePeriods, longPeriods);

    /// <summary>
    /// Calculates the Ultimate Oscillator for a series of bars.
    /// </summary>
    /// <param name="bars">Source list of bars.</param>
    /// <param name="shortPeriods">Number of short lookback periods.</param>
    /// <param name="middlePeriods">Number of middle lookback periods.</param>
    /// <param name="longPeriods">Number of long lookback periods.</param>
    /// <returns>A list of UltimateResult containing the Ultimate Oscillator values.</returns>
    private static List<UltimateResult> CalcUltimate(
        this List<BarD> bars,
        int shortPeriods,
        int middlePeriods,
        int longPeriods)
    {
        Validate(shortPeriods, middlePeriods, longPeriods);

        int length = bars.Count;
        List<UltimateResult> results = [with(length)];
        UltimateState state = new(shortPeriods, middlePeriods, longPeriods);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];

            results.Add(new(
                Timestamp: q.Timestamp,
                Ultimate: state.Increment(q.High, q.Low, q.Close).NaN2Null()));
        }

        return results;
    }
}
