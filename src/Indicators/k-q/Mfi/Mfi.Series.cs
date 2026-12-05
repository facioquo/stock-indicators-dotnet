namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Money Flow Index (MFI) for a series of bars indicator.
/// </summary>
public static partial class Mfi
{
    /// <summary>
    /// Converts a list of bars to Money Flow Index (MFI) results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Number of periods to use for the MFI calculation. Default is 14.</param>
    /// <returns>A list of <see cref="MfiResult"/> containing the MFI values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are out of range.</exception>
    public static IReadOnlyList<MfiResult> ToMfi(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => bars
            .ToBarDList()
            .CalcMfi(lookbackPeriods);

    private static List<MfiResult> CalcMfi(
        this List<BarD> bars,
        int lookbackPeriods)
    {
        Validate(lookbackPeriods);

        int length = bars.Count;
        List<MfiResult> results = [with(length)];
        MfiState state = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];
            double mfi = state.Increment(i, q.High, q.Low, q.Close, q.Volume);

            results.Add(new(
                Timestamp: q.Timestamp,
                Mfi: mfi.NaN2Null()));
        }

        return results;
    }
}
