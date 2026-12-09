namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Commodity Channel Index (CCI) on a series of bars indicator.
/// </summary>
public static partial class Cci
{
    /// <summary>
    /// Calculates the Commodity Channel Index (CCI) for a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A read-only list of <see cref="CciResult"/> containing the CCI calculation results.</returns>
    public static IReadOnlyList<CciResult> ToCci(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 20)
        => bars
            .ToBarDList()
            .CalcCci(lookbackPeriods);

    /// <summary>
    /// Calculates the Commodity Channel Index (CCI) for a series of bars.
    /// </summary>
    /// <param name="bars">Source list of bars.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A list of <see cref="CciResult"/> containing the CCI calculation results.</returns>
    private static List<CciResult> CalcCci(
        this List<BarD> bars,
        int lookbackPeriods)
    {
        Validate(lookbackPeriods);

        int length = bars.Count;
        List<CciResult> results = [with(length)];
        RollingWindow<double> window = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];

            results.Add(new(
                Timestamp: q.Timestamp,
                Cci: Increment(window, lookbackPeriods, q.High, q.Low, q.Close).NaN2Null()));
        }

        return results;
    }
}
