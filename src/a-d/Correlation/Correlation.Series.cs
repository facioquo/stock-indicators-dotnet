namespace Skender.Stock.Indicators;

// CORRELATION COEFFICIENT (SERIES)
public static partial class Indicator
{
    internal static List<CorrResult> CalcCorrelation(
        this List<(DateTime, double)> tpListA,
        List<(DateTime, double)> tpListB,
        int lookbackPeriods)
    {
        // check parameter arguments
        ValidateCorrelation(tpListA, tpListB, lookbackPeriods);

        // initialize
        int length = tpListA.Count;
        List<CorrResult> results = new(length);

        // roll through quotes
        for (int i = 0; i < length; i++)
        {
            (DateTime aDate, double _) = tpListA[i];
            (DateTime bDate, double _) = tpListB[i];

            if (aDate != bDate)
            {
                throw new InvalidQuotesException(nameof(tpListA), aDate,
                    "Date sequence does not match.  Correlation requires matching dates in provided histories.");
            }

            CorrResult r = new(aDate);
            results.Add(r);

            // calculate correlation
            if (i >= lookbackPeriods - 1)
            {
                double[] dataA = new double[lookbackPeriods];
                double[] dataB = new double[lookbackPeriods];
                int z = 0;

                for (int p = i + 1 - lookbackPeriods; p <= i; p++)
                {
                    dataA[z] = tpListA[p].Item2;
                    dataB[z] = tpListB[p].Item2;

                    z++;
                }

                r.PeriodCorrelation(dataA, dataB);
            }
        }

        return results;
    }

    // calculate correlation
    private static void PeriodCorrelation(
        this CorrResult r,
        double[] dataA,
        double[] dataB)
    {
        int length = dataA.Length;
        double sumA = 0;
        double sumB = 0;

        for (int i = 0; i < length; i++)
        {
            sumA += dataA[i];
            sumB += dataB[i];
        }

        double avgA = Numerix.AreEqual(dataA) ? dataA[0] : sumA / length;
        double avgB = Numerix.AreEqual(dataB) ? dataB[0] : sumB / length;

        // sum deviations in a second pass: the average of the squares minus the square
        // of the average loses most of its digits when a series barely moves
        double sumSqA = 0;
        double sumSqB = 0;
        double sumAB = 0;

        for (int i = 0; i < length; i++)
        {
            double devA = dataA[i] - avgA;
            double devB = dataB[i] - avgB;

            sumSqA += devA * devA;
            sumSqB += devB * devB;
            sumAB += devA * devB;
        }

        double varA = sumSqA / length;
        double varB = sumSqB / length;
        double cov = sumAB / length;
        double divisor = Math.Sqrt(varA * varB);

        r.VarianceA = varA.NaN2Null();
        r.VarianceB = varB.NaN2Null();
        r.Covariance = cov.NaN2Null();
        r.Correlation = (divisor == 0) ? null : Math.Max(-1, Math.Min(1, cov / divisor)).NaN2Null();
        r.RSquared = r.Correlation * r.Correlation;
    }

    // parameter validation
    private static void ValidateCorrelation(
        List<(DateTime, double)> quotesA,
        List<(DateTime, double)> quotesB,
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for Correlation.");
        }

        // check quotes
        if (quotesA.Count != quotesB.Count)
        {
            throw new InvalidQuotesException(
                nameof(quotesB),
                "B quotes should have at least as many records as A quotes for Correlation.");
        }
    }
}
