namespace Skender.Stock.Indicators;

// TRUE STRENGTH INDEX (SERIES)
public static partial class Indicator
{
    internal static List<TsiResult> CalcTsi(
        this List<(DateTime, double)> tpList,
        int lookbackPeriods,
        int smoothPeriods,
        int signalPeriods)
    {
        // check parameter arguments
        ValidateTsi(lookbackPeriods, smoothPeriods, signalPeriods);

        // initialize
        int length = tpList.Count;
        double mult1 = 2d / (lookbackPeriods + 1);
        double mult2 = 2d / (smoothPeriods + 1);
        double multS = 2d / (signalPeriods + 1);
        List<TsiResult> results = new(length);

        double[] c = new double[length]; // price change
        double[] cs1 = new double[length]; // smooth 1
        double[] cs2 = new double[length]; // smooth 2

        double[] a = new double[length]; // abs of price change
        double[] as1 = new double[length]; // smooth 1
        double[] as2 = new double[length]; // smooth 2

        double[] tsi = new double[length];
        double[] signal = new double[length];

        // roll through quotes
        for (int i = 0; i < length; i++)
        {
            (DateTime date, double value) = tpList[i];

            TsiResult r = new(date);
            results.Add(r);

            // price change
            c[i] = i > 0 ? value - tpList[i - 1].Item2 : double.NaN;
            a[i] = Math.Abs(c[i]);

            // first smoothing
            SmoothTsi(c, cs1, i, lookbackPeriods, mult1);
            SmoothTsi(a, as1, i, lookbackPeriods, mult1);

            // second smoothing
            SmoothTsi(cs1, cs2, i, smoothPeriods, mult2);
            SmoothTsi(as1, as2, i, smoothPeriods, mult2);

            tsi[i] = (as2[i] != 0) ? 100d * (cs2[i] / as2[i]) : double.NaN;
            r.Tsi = tsi[i].NaN2Null();

            // signal line
            if (signalPeriods > 0)
            {
                SmoothTsi(tsi, signal, i, signalPeriods, multS);
                r.Signal = signal[i].NaN2Null();
            }
        }

        return results;
    }

    // exponential smoothing, re/initialized as SMA when there is no prior value
    private static void SmoothTsi(
        double[] values, double[] smoothed, int i, int periods, double multiplier)
    {
        double prior = i > 0 ? smoothed[i - 1] : double.NaN;

        if (!double.IsNaN(prior))
        {
            smoothed[i] = ((values[i] - prior) * multiplier) + prior;
            return;
        }

        if (i + 1 < periods)
        {
            smoothed[i] = double.NaN;
            return;
        }

        double sum = 0;
        for (int p = i + 1 - periods; p <= i; p++)
        {
            sum += values[p];
        }

        smoothed[i] = sum / periods;
    }

    // parameter validation
    private static void ValidateTsi(
        int lookbackPeriods,
        int smoothPeriods,
        int signalPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for TSI.");
        }

        if (smoothPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(smoothPeriods), smoothPeriods,
                "Smoothing periods must be greater than 0 for TSI.");
        }

        if (signalPeriods < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(signalPeriods), signalPeriods,
                "Signal periods must be greater than or equal to 0 for TSI.");
        }
    }
}
