namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Choppiness Index (CHOP) on a series of bars indicator.
/// </summary>
public static partial class Chop
{
    /// <summary>
    /// Calculates the Choppiness Index (CHOP) for a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A read-only list of <see cref="ChopResult"/> containing the CHOP calculation results.</returns>
    public static IReadOnlyList<ChopResult> ToChop(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => bars
            .ToBarDList()
            .CalcChop(lookbackPeriods);

    private static List<ChopResult> CalcChop(
        this List<BarD> bars,
        int lookbackPeriods)
    {
        Validate(lookbackPeriods);

        int length = bars.Count;
        List<ChopResult> results = [with(length)];
        ChopState state = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];
            results.Add(new(q.Timestamp, state.Increment(q.High, q.Low, q.Close)));
        }

        return results;
    }
}
