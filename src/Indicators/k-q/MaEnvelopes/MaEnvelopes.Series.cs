using System.Globalization;

namespace FacioQuo.Stock.Indicators;

#pragma warning disable IDE0072 // Missing cases in switch statement

/// <summary>
/// Moving Average Envelopes for a series of bars indicator.
/// </summary>
public static partial class MaEnvelopes
{
    /// <summary>
    /// Converts a list of source values to Moving Average Envelope results.
    /// </summary>
    /// <param name="source">List of source values to transform.</param>
    /// <param name="lookbackPeriods">Number of periods for the moving average.</param>
    /// <param name="percentOffset">Percentage offset for the envelopes. Default is 2.5.</param>
    /// <param name="movingAverageType">Type of moving average to use. Default is SMA.</param>
    /// <returns>A list of Moving Average Envelope results.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the moving average type is not supported.</exception>
    public static IReadOnlyList<MaEnvelopeResult> ToMaEnvelopes(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods,
        double percentOffset = 2.5,
        MaType movingAverageType = MaType.SMA)
    {
        // the centerline indicator validates its own arguments
        Validate(percentOffset);

        double offsetRatio = percentOffset / 100d;

        IReadOnlyList<IReusable> centerline = movingAverageType switch {
            MaType.ALMA => source.ToAlma(lookbackPeriods, AlmaOffset, AlmaSigma),
            MaType.DEMA => source.ToDema(lookbackPeriods),
            MaType.EMA => source.ToEma(lookbackPeriods),
            MaType.EPMA => source.ToEpma(lookbackPeriods),
            MaType.HMA => source.ToHma(lookbackPeriods),
            MaType.SMA => source.ToSma(lookbackPeriods),
            MaType.SMMA => source.ToSmma(lookbackPeriods),
            MaType.TEMA => source.ToTema(lookbackPeriods),
            MaType.WMA => source.ToWma(lookbackPeriods),

            _ => throw new ArgumentOutOfRangeException(
                    nameof(movingAverageType), movingAverageType,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Moving Average Envelopes does not support {0}.",
                        Enum.GetName(movingAverageType)))
        };

        List<MaEnvelopeResult> results = [with(centerline.Count)];

        for (int i = 0; i < centerline.Count; i++)
        {
            IReusable ma = centerline[i];
            results.Add(Increment(ma.Timestamp, ma.Value, offsetRatio));
        }

        return results;
    }
}
