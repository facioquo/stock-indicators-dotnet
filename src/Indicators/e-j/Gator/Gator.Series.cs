namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Gator Oscillator indicator.
/// </summary>
public static partial class Gator
{
    /// <summary>
    /// Converts a list of time-series values to Gator Oscillator results.
    /// </summary>
    /// <param name="source">List of time-series values to transform.</param>
    /// <returns>A list of Gator Oscillator results.</returns>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static IReadOnlyList<GatorResult> ToGator(
        this IReadOnlyList<IReusable> source)
        => source
            .ToAlligator()
            .ToGator();

    /// <summary>
    /// Converts a list of Alligator results to Gator Oscillator results.
    /// </summary>
    /// <param name="alligator">List of Alligator results.</param>
    /// <returns>A list of Gator Oscillator results.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the alligator list is null.</exception>
    public static IReadOnlyList<GatorResult> ToGator(
        this IReadOnlyList<AlligatorResult> alligator)
    {
        ArgumentNullException.ThrowIfNull(alligator);

        int length = alligator.Count;
        List<GatorResult> results = [with(length)];

        if (length > 0)
        {
            results.Add(new(alligator[0].Timestamp));
        }

        for (int i = 1; i < length; i++)
        {
            results.Add(Increment(alligator[i], results[i - 1]));
        }

        return results;
    }
}
