namespace Skender.Stock.Indicators;

// TRIPLE EXPONENTIAL MOVING AVERAGE - TEMA (SERIES)
public static partial class Indicator
{
    // calculate series
    internal static List<TemaResult> CalcTema(
        this List<(DateTime, double)> tpList,
        int lookbackPeriods)
    {
        // check parameter arguments
        ValidateTema(lookbackPeriods);

        // initialize
        int length = tpList.Count;
        List<TemaResult> results = new(length);

        double k = 2d / (lookbackPeriods + 1);
        double lastEma1 = double.NaN;
        double lastEma2 = double.NaN;
        double lastEma3 = double.NaN;

        // roll through quotes
        for (int i = 0; i < length; i++)
        {
            (DateTime date, double value) = tpList[i];

            TemaResult r = new(date);
            results.Add(r);

            if (i < lookbackPeriods - 1)
            {
                continue;
            }

            // re/initialize as SMA when there is no prior EMA
            if (double.IsNaN(lastEma3))
            {
                lastEma1 = lastEma2 = lastEma3 = tpList.WindowAverage(i, lookbackPeriods);
            }
            else
            {
                lastEma1 += k * (value - lastEma1);
                lastEma2 += k * (lastEma1 - lastEma2);
                lastEma3 += k * (lastEma2 - lastEma3);
            }

            r.Tema = ((3 * lastEma1) - (3 * lastEma2) + lastEma3).NaN2Null();
        }

        return results;
    }

    // parameter validation
    private static void ValidateTema(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for TEMA.");
        }
    }
}
