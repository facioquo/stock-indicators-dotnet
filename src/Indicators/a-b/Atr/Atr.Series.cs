namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the
/// Average True Range (ATR) from a series of bars.
/// </summary>
public static partial class Atr
{
    /// <summary>
    /// Calculates Average True Range (ATR) for a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A read-only list of ATR results.</returns>
    public static IReadOnlyList<AtrResult> ToAtr(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => bars
            .ToBarDList()
            .CalcAtr(lookbackPeriods);

    /// <summary>
    /// Calculates the Average True Range (ATR) for a list of bars.
    /// </summary>
    /// <param name="bars">List of bars.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A list of ATR results.</returns>
    internal static List<AtrResult> CalcAtr(
        this List<BarD> bars,
        int lookbackPeriods)
    {
        Validate(lookbackPeriods);

        int length = bars.Count;
        List<AtrResult> results = [with(length)];
        AtrState state = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];
            results.Add(state.Increment(i, q.Timestamp, q.High, q.Low, q.Close));
        }

        return results;
    }
}
