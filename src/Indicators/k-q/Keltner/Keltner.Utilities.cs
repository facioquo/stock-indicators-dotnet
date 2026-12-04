namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Keltner Channel indicator.
/// </summary>
public static partial class Keltner
{
    /// <summary>
    /// Removes empty (null) periods from the Keltner Channel results.
    /// </summary>
    /// <param name="results">List of Keltner Channel results to condense.</param>
    /// <returns>A condensed list of Keltner Channel results without null periods.</returns>
    public static IReadOnlyList<KeltnerResult> Condense(
        this IReadOnlyList<KeltnerResult> results)
    {
        List<KeltnerResult> resultsList = results
            .ToList();

        resultsList
            .RemoveAll(match:
                static x => x.UpperBand is null && x.LowerBand is null && x.Centerline is null);

        return resultsList.ToSortedList();
    }

    /// <summary>
    /// Removes the warmup periods and the further periods Keltner Channels needs for its values to converge.
    /// </summary>
    /// <param name="results">Keltner Channels results to evaluate.</param>
    /// <returns>Keltner Channels results with the warmup periods removed.</returns>
    public static IReadOnlyList<KeltnerResult> RemoveWarmupPeriods(
        this IReadOnlyList<KeltnerResult> results)
        => results.RemoveBeforeFirstValue(
            static x => x.Width != null,
            static i => Math.Max((2 * i) + 2, i + 101));

    /// <summary>
    /// Builds a Keltner Channel result from the EMA centerline and the ATR.
    /// </summary>
    /// <param name="timestamp">Timestamp of the result.</param>
    /// <param name="ema">EMA of the close, the centerline.</param>
    /// <param name="atr">Average True Range.</param>
    /// <param name="multiplier">ATR multiplier for the band width.</param>
    /// <returns>The Keltner Channel result.</returns>
    internal static KeltnerResult ToResult(
        DateTime timestamp, double? ema, double? atr, double multiplier)
    {
        double? atrSpan = atr * multiplier;

        return new KeltnerResult(
            Timestamp: timestamp,
            UpperBand: ema + atrSpan,
            Centerline: ema,
            LowerBand: ema - atrSpan,
            Width: ema == 0 ? null : 2 * atrSpan / ema) {
            Atr = atr
        };
    }

    /// <summary>
    /// Validates the parameters for the Keltner Channel calculation.
    /// </summary>
    /// <param name="emaPeriods">Number of periods for the EMA.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="atrPeriods">Number of periods for the ATR.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when any of the parameters are out of their valid range.
    /// </exception>
    internal static void Validate(
        int emaPeriods,
        double multiplier,
        int atrPeriods)
    {
        if (emaPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(emaPeriods), emaPeriods,
                "EMA periods must be greater than 1 for Keltner Channel.");
        }

        if (atrPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(atrPeriods), atrPeriods,
                "ATR periods must be greater than 1 for Keltner Channel.");
        }

        if (multiplier <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(multiplier), multiplier,
                "Multiplier must be greater than 0 for Keltner Channel.");
        }
    }
}
