namespace Skender.Stock.Indicators;

// RELATIVE STRENGTH INDEX (SERIES)
public static partial class Indicator
{
    internal static List<RsiResult> CalcRsi(
        this List<(DateTime Date, double Value)> tpList,
        int lookbackPeriods)
    {
        // check parameter arguments
        ValidateRsi(lookbackPeriods);

        // initialize
        int length = tpList.Count;
        double avgGain = double.NaN;
        double avgLoss = double.NaN;

        List<RsiResult> results = new(length);
        double[] gain = new double[length]; // gain
        double[] loss = new double[length]; // loss
        double lastValue;

        if (length == 0)
        {
            return results;
        }
        else
        {
            lastValue = tpList[0].Value;
        }

        // roll through quotes
        for (int i = 0; i < length; i++)
        {
            (DateTime date, double value) = tpList[i];

            RsiResult r = new(date);
            results.Add(r);

            if (double.IsNaN(value) || double.IsNaN(lastValue))
            {
                gain[i] = loss[i] = double.NaN;
            }
            else
            {
                gain[i] = (value > lastValue) ? value - lastValue : 0;
                loss[i] = (value < lastValue) ? lastValue - value : 0;
            }

            lastValue = value;

            if (i < lookbackPeriods)
            {
                continue;
            }

            // re/initialize average gain
            if (double.IsNaN(avgGain))
            {
                double sumGain = 0;
                double sumLoss = 0;

                for (int p = i + 1 - lookbackPeriods; p <= i; p++)
                {
                    sumGain += gain[p];
                    sumLoss += loss[p];
                }

                avgGain = sumGain / lookbackPeriods;
                avgLoss = sumLoss / lookbackPeriods;
            }
            else
            {
                avgGain = ((avgGain * (lookbackPeriods - 1)) + gain[i]) / lookbackPeriods;
                avgLoss = ((avgLoss * (lookbackPeriods - 1)) + loss[i]) / lookbackPeriods;

                // without a gain or loss, both averages shrink by the same factor, so RSI holds;
                // calculating it again would move its last digits
                if (gain[i] == 0 && loss[i] == 0 && lookbackPeriods > 1)
                {
                    r.Rsi = results[i - 1].Rsi;
                    continue;
                }
            }

            // calculate RSI, null when there are neither gains nor losses
            r.Rsi = avgLoss > 0 ? 100 - (100 / (1 + (avgGain / avgLoss)))
                : avgGain > 0 ? 100
                : null;
        }

        return results;
    }

    // parameter validation
    private static void ValidateRsi(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for RSI.");
        }
    }
}
