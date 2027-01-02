namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Average Directional Index (ADX) indicator.
/// </summary>
public static partial class Adx
{
    /// <summary>
    /// Calculates the Average Directional Index (ADX) from a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A list of ADX results.</returns>
    public static IReadOnlyList<AdxResult> ToAdx(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => bars
            .ToBarDList()
            .CalcAdx(lookbackPeriods);

    private static List<AdxResult> CalcAdx(
        this List<BarD> bars,
        int lookbackPeriods)
    {
        Validate(lookbackPeriods);

        int length = bars.Count;
        List<AdxResult> results = [with(length)];
        AdxState state = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];

            double priorAdx = i >= lookbackPeriods
                ? results[i - lookbackPeriods + 1].Adx.Null2NaN()
                : double.NaN;

            results.Add(ToResult(
                q.Timestamp,
                state.Increment(q.High, q.Low, q.Close),
                priorAdx));
        }

        return results;
    }
}
