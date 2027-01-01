namespace Skender.Stock.Indicators;

// MONEY FLOW INDEX (SERIES)
public static partial class Indicator
{
    internal static List<DynamicResult> CalcDynamic(
        this List<(DateTime, double)> tpList,
        int lookbackPeriods,
        double kFactor)
    {
        // check parameter arguments
        ValidateDynamic(lookbackPeriods, kFactor);

        // initialize
        int length = tpList.Count;
        List<DynamicResult> results = new(length);

        if (length == 0)
        {
            return results;
        }

        double prevMD = tpList[0].Item2;

        // roll through quotes, to get preliminary data
        for (int i = 0; i < length; i++)
        {
            (DateTime date, double value) = tpList[i];

            DynamicResult r = new(date);
            results.Add(r);

            double md = prevMD + ((value - prevMD) /
                (kFactor * lookbackPeriods * Math.Pow(value / prevMD, 4)));

            // overflows when value is near zero
            if (i > 0 && prevMD != 0 && !double.IsNaN(md) && !double.IsInfinity(md))
            {
                r.Dynamic = md;
                prevMD = md;
            }

            // re/initialize when incalculable
            else
            {
                prevMD = value;
            }
        }

        return results;
    }

    // parameter validation
    private static void ValidateDynamic(
        int lookbackPeriods,
        double kFactor)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for DYNAMIC.");
        }

        if (kFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(kFactor), kFactor,
                "K-Factor range adjustment must be greater than 0 for DYNAMIC.");
        }
    }
}
