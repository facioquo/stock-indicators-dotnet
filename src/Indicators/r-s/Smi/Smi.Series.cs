namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Stochastic Momentum Index (SMI) indicator.
/// </summary>
public static partial class Smi
{
    /// <summary>
    /// Converts a list of bars to SMI results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Number of periods for the lookback window.</param>
    /// <param name="firstSmoothPeriods">Number of periods for the first smoothing.</param>
    /// <param name="secondSmoothPeriods">Number of periods for the second smoothing.</param>
    /// <param name="signalPeriods">Number of periods for the signal line smoothing.</param>
    /// <returns>A list of SMI results.</returns>
    public static IReadOnlyList<SmiResult> ToSmi(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 13,
        int firstSmoothPeriods = 25,
        int secondSmoothPeriods = 2,
        int signalPeriods = 9)
        => bars
            .ToBarDList()
            .CalcSmi(
                lookbackPeriods,
                firstSmoothPeriods,
                secondSmoothPeriods,
                signalPeriods);

    /// <summary>
    /// Calculates the SMI for a list of bars.
    /// </summary>
    /// <param name="bars">Source list of bars.</param>
    /// <param name="lookbackPeriods">Number of periods for the lookback window.</param>
    /// <param name="firstSmoothPeriods">Number of periods for the first smoothing.</param>
    /// <param name="secondSmoothPeriods">Number of periods for the second smoothing.</param>
    /// <param name="signalPeriods">Number of periods for the signal line smoothing.</param>
    /// <returns>A list of SMI results.</returns>
    private static List<SmiResult> CalcSmi(
        this List<BarD> bars,
        int lookbackPeriods,
        int firstSmoothPeriods,
        int secondSmoothPeriods,
        int signalPeriods)
    {
        Validate(
            lookbackPeriods,
            firstSmoothPeriods,
            secondSmoothPeriods,
            signalPeriods);

        int length = bars.Count;
        List<SmiResult> results = [with(length)];

        SmiState state = new(
            lookbackPeriods,
            2d / (firstSmoothPeriods + 1),
            2d / (secondSmoothPeriods + 1),
            2d / (signalPeriods + 1));

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];
            (double smi, double signal) = state.Increment(q.High, q.Low, q.Close);

            results.Add(new(
                Timestamp: q.Timestamp,
                Smi: smi.NaN2Null(),
                Signal: signal.NaN2Null()));
        }

        return results;
    }
}
