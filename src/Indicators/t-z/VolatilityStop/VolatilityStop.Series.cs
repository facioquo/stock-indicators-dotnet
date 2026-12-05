namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Volatility Stop indicator.
/// </summary>
public static partial class VolatilityStop
{
    /// <summary>
    /// Calculates the Volatility Stop for a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier for the Average True Range.</param>
    /// <returns>A list of VolatilityStopResult containing the Volatility Stop values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="bars"/> is null.</exception>
    public static IReadOnlyList<VolatilityStopResult> ToVolatilityStop(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 7,
        double multiplier = 3)
        => bars
            .ToBarDList()
            .CalcVolatilityStop(lookbackPeriods, multiplier);

    private static List<VolatilityStopResult> CalcVolatilityStop(
        this List<BarD> bars,
        int lookbackPeriods,
        double multiplier)
    {
        Validate(lookbackPeriods, multiplier);

        int length = bars.Count;
        List<VolatilityStopResult> results = [with(length)];
        List<AtrResult> atrList = bars.CalcAtr(lookbackPeriods);
        VolatilityStopState state = new(lookbackPeriods, multiplier);

        for (int i = 0; i < length; i++)
        {
            double prevAtr = i > 0 ? atrList[i - 1].Atr.Null2NaN() : double.NaN;
            results.Add(state.Increment(bars[i].Timestamp, bars[i].Close, prevAtr));
        }

        // remove trend to first stop, since it is a guess
        int cutIndex = results.FindIndex(static x => x.IsStop ?? false);

        for (int d = 0; d <= cutIndex; d++)
        {
            results[d] = results[d].Unset();
        }

        return results;
    }
}
