namespace FacioQuo.Stock.Indicators;

/// <summary>
/// True Range (TR) from a list of bars indicator.
/// </summary>
public static partial class Tr
{
    /// <summary>
    /// Converts a list of bars to a list of True Range (TR) results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <returns>A list of True Range (TR) results.</returns>
    public static IReadOnlyList<TrResult> ToTr(
        this IReadOnlyList<IBar> bars)
        => bars
            .ToBarDList()
            .CalcTr();

    private static List<TrResult> CalcTr(
        this List<BarD> bars)
    {
        int length = bars.Count;
        List<TrResult> results = [with(length)];

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];

            results.Add(new TrResult(
                Timestamp: q.Timestamp,
                Tr: i == 0 ? null : Increment(q.High, q.Low, bars[i - 1].Close)));
        }

        return results;
    }
}
