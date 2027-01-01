namespace Skender.Stock.Indicators;

// EXPONENTIAL MOVING AVERAGE (SERIES)
public static partial class Indicator
{
    internal static List<EmaResult> CalcEma(
        this List<(DateTime, double)> tpList,
        int lookbackPeriods)
    {
        // check parameter arguments
        EmaBase.Validate(lookbackPeriods);

        // initialize
        int length = tpList.Count;
        List<EmaResult> results = new(length);

        double lastEma = double.NaN;
        double k = 2d / (lookbackPeriods + 1);

        // roll through quotes
        for (int i = 0; i < length; i++)
        {
            (DateTime date, double value) = tpList[i];
            EmaResult r = new(date);
            results.Add(r);

            if (i + 1 >= lookbackPeriods)
            {
                // re/initialize as SMA when there is no prior EMA
                lastEma = double.IsNaN(lastEma)
                    ? tpList.WindowAverage(i, lookbackPeriods)
                    : EmaBase.Increment(value, lastEma, k);

                r.Ema = lastEma.NaN2Null();
            }
        }

        return results;
    }
}
