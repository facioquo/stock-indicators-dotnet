namespace Skender.Stock.Indicators;

// DOUBLE EXPONENTIAL MOVING AVERAGE - DEMA (SERIES)
public static partial class Indicator
{
    internal static List<DemaResult> CalcDema(
        this List<(DateTime, double)> tpList,
        int lookbackPeriods)
    {
        // check parameter arguments
        ValidateDema(lookbackPeriods);

        // initialize
        int length = tpList.Count;
        List<DemaResult> results = new(length);

        double k = 2d / (lookbackPeriods + 1);
        double lastEma1 = double.NaN;
        double lastEma2 = double.NaN;

        // roll through quotes
        for (int i = 0; i < length; i++)
        {
            (DateTime date, double value) = tpList[i];

            DemaResult r = new(date);
            results.Add(r);

            if (i < lookbackPeriods - 1)
            {
                continue;
            }

            // re/initialize as SMA when there is no prior EMA
            if (double.IsNaN(lastEma2))
            {
                lastEma1 = lastEma2 = tpList.WindowAverage(i, lookbackPeriods);
            }
            else
            {
                lastEma1 += k * (value - lastEma1);
                lastEma2 += k * (lastEma1 - lastEma2);
            }

            r.Dema = ((2d * lastEma1) - lastEma2).NaN2Null();
        }

        return results;
    }

    // parameter validation
    private static void ValidateDema(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for DEMA.");
        }
    }
}
