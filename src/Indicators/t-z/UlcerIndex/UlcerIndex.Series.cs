namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Ulcer Index indicator.
/// </summary>
public static partial class UlcerIndex
{
    /// <summary>
    /// Calculates the Ulcer Index for a series of data.
    /// </summary>
    /// <param name="source">Source list of data.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A list of UlcerIndexResult containing the Ulcer Index values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public static IReadOnlyList<UlcerIndexResult> ToUlcerIndex(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 14)
    {
        // check parameter arguments
        ArgumentNullException.ThrowIfNull(source);
        Validate(lookbackPeriods);

        // initialize
        int length = source.Count;
        List<UlcerIndexResult> results = [with(length)];

        for (int i = 0; i < length; i++)
        {
            results.Add(new UlcerIndexResult(
                Timestamp: source[i].Timestamp,
                UlcerIndex: i + 1 >= lookbackPeriods
                    ? Increment(source, i, lookbackPeriods).NaN2Null()
                    : null));
        }

        return results;
    }
}
