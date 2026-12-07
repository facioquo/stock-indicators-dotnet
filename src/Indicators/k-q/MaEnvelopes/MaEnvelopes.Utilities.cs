namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Moving Average Envelopes.
/// </summary>
public static partial class MaEnvelopes
{
    // ALMA settings for the centerline
    internal const double AlmaOffset = 0.85;
    internal const double AlmaSigma = 6;

    /// <summary>
    /// Creates the exception for a moving average type that has no centerline implementation here.
    /// </summary>
    /// <param name="movingAverageType">The unsupported type.</param>
    /// <returns>The exception to throw.</returns>
    internal static ArgumentOutOfRangeException Unsupported(MaType movingAverageType)
        => new(
            nameof(movingAverageType),
            movingAverageType,
            string.Format(
                CultureInfo.InvariantCulture,
                "Moving Average Envelopes does not support {0}.",
                Enum.GetName(movingAverageType)));

    /// <summary>
    /// Offsets a moving average value into envelopes.
    /// </summary>
    /// <param name="timestamp">Timestamp of the period.</param>
    /// <param name="centerline">Moving average value, NaN when incalculable.</param>
    /// <param name="offsetRatio">Envelope offset as a ratio of the centerline.</param>
    /// <returns>Moving Average Envelopes result.</returns>
    internal static MaEnvelopeResult Increment(
        DateTime timestamp,
        double centerline,
        double offsetRatio)
    {
        double? ma = centerline.NaN2Null();

        return new MaEnvelopeResult(
            Timestamp: timestamp,
            Centerline: ma,
            UpperEnvelope: ma + (ma * offsetRatio),
            LowerEnvelope: ma - (ma * offsetRatio));
    }

    /// <summary>
    /// Removes empty (null) periods from the Moving Average Envelope results.
    /// </summary>
    /// <param name="results">List of Moving Average Envelope results.</param>
    /// <returns>A list of Moving Average Envelope results with empty periods removed.</returns>
    public static IReadOnlyList<MaEnvelopeResult> Condense(
        this IReadOnlyList<MaEnvelopeResult> results)
    {
        List<MaEnvelopeResult> resultsList = results
            .ToList();

        resultsList
            .RemoveAll(match:
                static x => x.UpperEnvelope is null && x.LowerEnvelope is null && x.Centerline is null);

        return resultsList.ToSortedList();
    }

    /// <summary>
    /// Validates the parameters for the Moving Average Envelopes calculation.
    /// </summary>
    /// <param name="percentOffset">Percentage offset for the envelopes.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the percent offset is less than or equal to 0.</exception>
    internal static void Validate(
        double percentOffset)
    {
        // check parameter arguments
        if (percentOffset <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(percentOffset), percentOffset,
                "Percent Offset must be greater than 0 for Moving Average Envelopes.");
        }
    }
}
