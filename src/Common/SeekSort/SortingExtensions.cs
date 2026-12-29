namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides extension methods for sorting a series of elements.
/// </summary>
public static class SortingExtensions
{
    /// <summary>
    /// Sorts the series by their timestamps in ascending order.
    /// </summary>
    /// <typeparam name="T">Type of record</typeparam>
    /// <param name="series">Series of elements to sort.</param>
    /// <returns>A read-only list of the sorted elements.</returns>
    public static IReadOnlyList<T> ToSortedList<T>(
        this IEnumerable<T> series)
        where T : ISeries
        => series
            .OrderBy(static x => x.Timestamp)
            .ToList();
}
