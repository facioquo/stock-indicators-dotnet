namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Donchian Channels indicator.
/// </summary>
public static partial class Donchian
{
    /// <summary>
    /// Converts a list of bars to Donchian Channel results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A list of Donchian Channel results.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public static IReadOnlyList<DonchianResult> ToDonchian(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 20)
    {
        // check parameter arguments
        ArgumentNullException.ThrowIfNull(bars);
        Validate(lookbackPeriods);

        // initialize
        int length = bars.Count;
        List<DonchianResult> results = [with(length)];

        // convert each price once, not once per window it falls in
        double[] highs = new double[length];
        double[] lows = new double[length];

        for (int i = 0; i < length; i++)
        {
            IBar q = bars[i];
            highs[i] = (double)q.High;
            lows[i] = (double)q.Low;
        }

        // roll through source values
        for (int i = 0; i < length; i++)
        {
            DateTime timestamp = bars[i].Timestamp;

            if (i >= lookbackPeriods)
            {
                double highHigh = double.MinValue;
                double lowLow = double.MaxValue;

                // high/low over prior periods
                for (int p = i - lookbackPeriods; p < i; p++)
                {
                    if (highs[p] > highHigh)
                    {
                        highHigh = highs[p];
                    }

                    if (lows[p] < lowLow)
                    {
                        lowLow = lows[p];
                    }
                }

                results.Add(ToResult(timestamp, highHigh, lowLow));
            }
            else
            {
                results.Add(new(timestamp));
            }
        }

        return results;
    }
}
