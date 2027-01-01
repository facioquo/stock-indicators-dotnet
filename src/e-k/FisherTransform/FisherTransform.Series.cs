namespace Skender.Stock.Indicators;

// FISHER TRANSFORM (SERIES)
public static partial class Indicator
{
    internal static List<FisherTransformResult> CalcFisherTransform(
        this List<(DateTime, double)> tpList,
        int lookbackPeriods)
    {
        // check parameter arguments
        ValidateFisherTransform(lookbackPeriods);

        // initialize
        int length = tpList.Count;
        double[] pr = new double[length]; // median price
        double[] xv = new double[length]; // price transform "value"
        List<FisherTransformResult> results = new(length);

        // roll through quotes
        for (int i = 0; i < tpList.Count; i++)
        {
            (DateTime date, double value) = tpList[i];
            pr[i] = value;

            double minPrice = pr[i];
            double maxPrice = pr[i];

            for (int p = Math.Max(i - lookbackPeriods + 1, 0); p <= i; p++)
            {
                minPrice = Math.Min(pr[p], minPrice);
                maxPrice = Math.Max(pr[p], maxPrice);
            }

            FisherTransformResult r = new(date);
            results.Add(r);

            // re/initialize at the first period and after NaN values
            double? priorFisher = i > 0 ? results[i - 1].Fisher : null;
            double priorXv = priorFisher is null ? 0 : xv[i - 1];

            xv[i] = maxPrice != minPrice
                ? (0.33 * 2 * (((pr[i] - minPrice) / (maxPrice - minPrice)) - 0.5))
                      + (0.67 * priorXv)
                : 0;

            xv[i] = (xv[i] > 0.99) ? 0.999 : xv[i];
            xv[i] = (xv[i] < -0.99) ? -0.999 : xv[i];

            r.Fisher = ((0.5 * Math.Log((1 + xv[i]) / (1 - xv[i])))
                  + (0.5 * (priorFisher ?? 0))).NaN2Null();

            r.Trigger = priorFisher;
        }

        return results;
    }

    // parameter validation
    private static void ValidateFisherTransform(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for Fisher Transform.");
        }
    }
}
