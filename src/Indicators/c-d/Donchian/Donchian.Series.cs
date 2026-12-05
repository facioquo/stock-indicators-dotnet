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

        // roll through source values
        for (int i = 0; i < length; i++)
        {
            IBar q = bars[i];

            if (i >= lookbackPeriods)
            {
                double highHigh = double.MinValue;
                double lowLow = double.MaxValue;

                // high/low over prior periods
                for (int p = i - lookbackPeriods; p < i; p++)
                {
                    IBar d = bars[p];

                    if ((double)d.High > highHigh)
                    {
                        highHigh = (double)d.High;
                    }

                    if ((double)d.Low < lowLow)
                    {
                        lowLow = (double)d.Low;
                    }
                }

                results.Add(ToResult(q.Timestamp, highHigh, lowLow));
            }
            else
            {
                results.Add(new(q.Timestamp));
            }
        }

        return results;
    }
}
