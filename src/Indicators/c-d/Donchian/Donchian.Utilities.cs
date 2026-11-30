namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Donchian Channel calculations.
/// </summary>
public static partial class Donchian
{
    /// <summary>
    /// Removes empty (null) periods from the Donchian Channel results.
    /// </summary>
    /// <inheritdoc cref="ReusableExtensions.Condense{T}(IReadOnlyList{T})"/>
    public static IReadOnlyList<DonchianResult> Condense(
        this IReadOnlyList<DonchianResult> results)
    {
        List<DonchianResult> resultsList = results
            .ToList();

        resultsList
            .RemoveAll(match:
                static x => x.UpperBand is null && x.LowerBand is null && x.Centerline is null);

        return resultsList.ToSortedList();
    }

    /// <summary>
    /// Removes the leading Donchian Channels results that have no calculated value.
    /// </summary>
    /// <param name="results">Donchian Channels results to evaluate.</param>
    /// <returns>Donchian Channels results with the warmup periods removed.</returns>
    public static IReadOnlyList<DonchianResult> RemoveWarmupPeriods(
        this IReadOnlyList<DonchianResult> results)
        => results.RemoveBeforeFirstValue(static x => x.Width != null);

    /// <summary>
    /// Builds a result from the highest high and lowest low of the prior periods.
    /// </summary>
    /// <param name="timestamp">Timestamp of the result.</param>
    /// <param name="upperBand">Highest high of the prior periods.</param>
    /// <param name="lowerBand">Lowest low of the prior periods.</param>
    /// <returns>The Donchian Channel result.</returns>
    internal static DonchianResult ToResult(
        DateTime timestamp, double upperBand, double lowerBand)
    {
        double centerline = (upperBand + lowerBand) / 2d;

        return new DonchianResult(
            Timestamp: timestamp,
            UpperBand: upperBand,
            Centerline: centerline,
            LowerBand: lowerBand,
            Width: centerline == 0 ? null : (upperBand - lowerBand) / centerline);
    }

    /// <summary>
    /// Validates the lookback periods for Donchian Channel calculations.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the lookback periods are less than or equal to 0.
    /// </exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for Donchian Channel.");
        }
    }
}
