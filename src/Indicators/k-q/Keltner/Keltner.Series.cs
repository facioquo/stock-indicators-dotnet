namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Keltner Channels for a series of bars indicator.
/// </summary>
public static partial class Keltner
{
    /// <summary>
    /// Converts a list of bars to Keltner Channel results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="emaPeriods">Number of periods for the EMA.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="atrPeriods">Number of periods for the ATR.</param>
    /// <returns>A list of Keltner Channel results.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are out of their valid range.</exception>
    public static IReadOnlyList<KeltnerResult> ToKeltner(
        this IReadOnlyList<IBar> bars,
        int emaPeriods = 20,
        double multiplier = 2,
        int atrPeriods = 10)
        => bars
            .ToBarDList()
            .CalcKeltner(emaPeriods, multiplier, atrPeriods);

    /// <summary>
    /// Calculates the Keltner Channel for a list of bars.
    /// </summary>
    /// <param name="bars">Source list of bars.</param>
    /// <param name="emaPeriods">Number of periods for the EMA.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="atrPeriods">Number of periods for the ATR.</param>
    /// <returns>A list of Keltner Channel results.</returns>
    private static List<KeltnerResult> CalcKeltner(
        this List<BarD> bars,
        int emaPeriods,
        double multiplier,
        int atrPeriods)
    {
        // check parameter arguments
        Validate(emaPeriods, multiplier, atrPeriods);

        // initialize
        int length = bars.Count;
        List<KeltnerResult> results = [with(length)];

        IReadOnlyList<EmaResult> emaResults
            = bars.ToEma(emaPeriods);

        List<AtrResult> atrResults
            = bars.CalcAtr(atrPeriods);

        int lookbackPeriods = Math.Max(emaPeriods, atrPeriods);

        // roll through source values
        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];

            if (i >= lookbackPeriods - 1)
            {
                results.Add(ToResult(q.Timestamp, emaResults[i].Ema, atrResults[i].Atr, multiplier));
            }
            else
            {
                results.Add(new(q.Timestamp));
            }
        }

        return results;
    }
}
