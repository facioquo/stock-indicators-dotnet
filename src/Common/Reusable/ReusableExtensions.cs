namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides extension methods for reusable types.
/// </summary>
public static class ReusableExtensions
{
    /// <summary>
    /// Converts a list of bars to a list of reusable types.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <returns>A list of reusable types.</returns>
    /// <exception cref="OverflowException">Thrown when the bar prices that a composite <paramref name="candlePart"/> averages sum outside the <see cref="decimal"/> range.</exception>
    public static IReadOnlyList<IReusable> ToReusable(
        this IReadOnlyList<IBar> bars,
        CandlePart candlePart)

        => bars
            .OrderBy(x => x.Timestamp)
            .Select(x => x.ToReusable(candlePart))
            .ToList();

    /// <summary>
    /// Removes non-essential records containing null or NaN values.
    /// </summary>
    /// <typeparam name="T">Any reusable result type.</typeparam>
    /// <param name="results">Indicator results to evaluate.</param>
    /// <returns>Time series of indicator results, condensed.</returns>
    public static IReadOnlyList<T> Condense<T>(
        this IReadOnlyList<T> results)
        where T : IReusable
    {
        List<T> resultsList = results
            .ToList();

        resultsList
            .RemoveAll(match:
                static x => double.IsNaN(x.Value));

        return resultsList;
    }

    /// <summary>
    /// Converts a bar to a basic chainable class.
    /// </summary>
    /// <param name="q">Bar to convert.</param>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <returns>A reusable type.</returns>
    internal static IReusable ToReusable(this IBar q, CandlePart candlePart)
        => q.ToBarPart(candlePart);
}
