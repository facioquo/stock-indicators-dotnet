namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Gator Oscillator calculations.
/// </summary>
public static partial class Gator
{
    /// <summary>
    /// Removes empty (null) periods from the Gator Oscillator results.
    /// </summary>
    /// <inheritdoc cref="ReusableExtensions.Condense{T}(IReadOnlyList{T})"/>
    public static IReadOnlyList<GatorResult> Condense(
        this IReadOnlyList<GatorResult> results)
    {
        List<GatorResult> resultsList = results
            .ToList();

        resultsList
            .RemoveAll(match:
                static x => x.Upper is null && x.Lower is null);

        return resultsList.ToSortedList();
    }

    /// <summary>
    /// Removes the warmup periods and the further periods Gator Oscillator needs for its values to converge.
    /// </summary>
    /// <param name="results">Gator Oscillator results to evaluate.</param>
    /// <returns>Gator Oscillator results with the warmup periods removed.</returns>
    public static IReadOnlyList<GatorResult> RemoveWarmupPeriods(
        this IReadOnlyList<GatorResult> results) => results.Remove(150);

    /// <summary>
    /// Calculates one Gator result from its Alligator result and the prior Gator result.
    /// </summary>
    /// <param name="a">Alligator result for the period.</param>
    /// <param name="prior">Gator result for the prior period.</param>
    /// <returns>The Gator result.</returns>
    internal static GatorResult Increment(AlligatorResult a, GatorResult prior)
    {
        double? upper = (a.Jaw - a.Teeth).Abs();
        double? lower = -(a.Teeth - a.Lips).Abs();

        return new GatorResult(
            Timestamp: a.Timestamp,
            Upper: upper,
            Lower: lower,
            UpperIsExpanding: upper is not null && prior.Upper is not null ? upper > prior.Upper : null,
            LowerIsExpanding: lower is not null && prior.Lower is not null ? lower < prior.Lower : null);
    }
}
