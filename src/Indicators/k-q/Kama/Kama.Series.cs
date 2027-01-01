namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Kaufman's Adaptive Moving Average (KAMA) indicator.
/// </summary>
public static partial class Kama
{
    /// <summary>
    /// Converts a list of source values to KAMA (Kaufman's Adaptive Moving Average) results.
    /// </summary>
    /// <param name="source">List of source values to transform.</param>
    /// <param name="erPeriods">Number of periods for the Efficiency Ratio (ER).</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <returns>A list of KAMA results.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are out of their valid range.</exception>
    public static IReadOnlyList<KamaResult> ToKama(
        this IReadOnlyList<IReusable> source,
        int erPeriods = 10,
        int fastPeriods = 2,
        int slowPeriods = 30)
    {
        // check parameter arguments
        ArgumentNullException.ThrowIfNull(source);
        Validate(erPeriods, fastPeriods, slowPeriods);

        // initialize
        int length = source.Count;
        List<KamaResult> results = [with(length)];

        double scFast = 2d / (fastPeriods + 1);
        double scSlow = 2d / (slowPeriods + 1);

        double prevKama = double.NaN;

        double[] values = new double[length];
        double[] pv = new double[length];

        for (int i = 0; i < length; i++)
        {
            values[i] = source[i].Value;
            pv[i] = i > 0 ? Math.Abs(values[i] - values[i - 1]) : double.NaN;
        }

        int start = 0; // first value after the last NaN

        // roll through source values
        for (int i = 0; i < length; i++)
        {
            // restart after a NaN
            if (double.IsNaN(values[i]))
            {
                start = i + 1;
                prevKama = double.NaN;
            }

            // skip incalculable periods
            if (i - start < erPeriods - 1)
            {
                results.Add(new(source[i].Timestamp));
                continue;
            }

            double er;
            double kama;

            if (!double.IsNaN(prevKama))
            {
                double newVal = values[i];
                double change = Math.Abs(newVal - values[i - erPeriods]);

                double sumPv = 0;
                foreach (double v in pv.AsSpan(i - erPeriods + 1, erPeriods))
                {
                    sumPv += v;
                }

                (er, kama) = Increment(scFast, scSlow, prevKama, newVal, change, sumPv);
            }

            // re/initialize
            else
            {
                er = double.NaN;
                kama = values[i];
            }

            results.Add(new KamaResult(
                Timestamp: source[i].Timestamp,
                Er: er.NaN2Null(),
                Kama: kama.NaN2Null()));

            prevKama = kama;
        }

        return results;
    }
}
