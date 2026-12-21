namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Heikin-Ashi indicator.
/// </summary>
public static partial class HeikinAshi
{
    /// <summary>
    /// Converts a list of bars to Heikin-Ashi results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <returns>A list of Heikin-Ashi results.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    /// <exception cref="OverflowException">Thrown when a bar's prices sum outside the <see cref="decimal"/> range.</exception>
    public static IReadOnlyList<HeikinAshiResult> ToHeikinAshi(
        this IReadOnlyList<IBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);

        int length = bars.Count;
        List<HeikinAshiResult> results = [with(length)];

        if (length == 0)
        {
            return results;
        }

        decimal prevOpen = bars[0].Open;
        decimal prevClose = bars[0].Close;

        for (int i = 0; i < length; i++)
        {
            HeikinAshiResult r = Increment(bars[i], prevOpen, prevClose);
            results.Add(r);

            prevOpen = r.Open;
            prevClose = r.Close;
        }

        return results;
    }
}
