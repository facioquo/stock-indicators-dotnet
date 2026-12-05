namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Vortex indicator.
/// </summary>
public static partial class Vortex
{
    /// <summary>
    /// Calculates the Vortex indicator for a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A list of VortexResult containing the Vortex indicator values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="bars"/> is null.</exception>
    public static IReadOnlyList<VortexResult> ToVortex(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => bars
            .ToBarDList()
            .CalcVortex(lookbackPeriods);

    private static List<VortexResult> CalcVortex(
        this List<BarD> bars,
        int lookbackPeriods)
    {
        Validate(lookbackPeriods);

        int length = bars.Count;
        List<VortexResult> results = [with(length)];
        VortexState state = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];
            (double pvi, double nvi) = state.Increment(q.High, q.Low, q.Close);
            results.Add(new(q.Timestamp, pvi.NaN2Null(), nvi.NaN2Null()));
        }

        return results;
    }
}
