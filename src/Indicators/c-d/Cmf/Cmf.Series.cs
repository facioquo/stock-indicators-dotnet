namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Chaikin Money Flow (CMF) on a series of bars indicator.
/// </summary>
public static partial class Cmf
{
    /// <summary>
    /// Calculates the Chaikin Money Flow (CMF) for a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A read-only list of <see cref="CmfResult"/> containing the CMF calculation results.</returns>
    public static IReadOnlyList<CmfResult> ToCmf(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 20)
        => bars
            .ToSortedList()
            .CalcCmf(lookbackPeriods);

    private static List<CmfResult> CalcCmf(
        this IReadOnlyList<IBar> source,
        int lookbackPeriods)
    {
        Validate(lookbackPeriods);

        int length = source.Count;
        List<CmfResult> results = [with(length)];
        CmfState state = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            results.Add(state.Increment(source[i]));
        }

        return results;
    }
}
