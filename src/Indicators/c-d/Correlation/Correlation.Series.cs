namespace FacioQuo.Stock.Indicators;

/// <summary>
/// the correlation coefficient on a series of bars indicator.
/// </summary>
public static partial class Correlation
{
    /// <summary>
    /// Calculates the correlation coefficient for two series of bars.
    /// </summary>
    /// <param name="sourceA">First source list of bars.</param>
    /// <param name="sourceB">Second source list of bars.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A read-only list of <see cref="CorrResult"/> containing the correlation calculation results.</returns>
    /// <exception cref="ArgumentNullException">Thrown when either sourceA or sourceB is null.</exception>
    /// <exception cref="InvalidBarsException">Thrown when the timestamps of sourceA and sourceB do not match.</exception>
    public static IReadOnlyList<CorrResult> ToCorrelation(
        this IReadOnlyList<IReusable> sourceA,
        IReadOnlyList<IReusable> sourceB,
        int lookbackPeriods)
    {
        // check parameter arguments
        ArgumentNullException.ThrowIfNull(sourceA);
        ArgumentNullException.ThrowIfNull(sourceB);
        Validate(sourceA, sourceB, lookbackPeriods);

        // initialize
        int length = sourceA.Count;
        List<CorrResult> results = [with(length)];
        int windowSize = Math.Min(lookbackPeriods, length);
        double[] dataA = new double[windowSize];
        double[] dataB = new double[windowSize];

        // roll through source values
        for (int i = 0; i < length; i++)
        {
            IReusable a = sourceA[i];
            IReusable b = sourceB[i];

            if (a.Timestamp != b.Timestamp)
            {
                throw new InvalidBarsException(
                    nameof(sourceA), a.Timestamp,
                    "Timestamp sequence does not match.  " +
                    "Correlation requires matching dates in provided histories.");
            }

            CorrResult r;

            // calculate correlation
            if (i >= lookbackPeriods - 1)
            {
                int z = 0;

                for (int p = i + 1 - lookbackPeriods; p <= i; p++)
                {
                    dataA[z] = sourceA[p].Value;
                    dataB[z] = sourceB[p].Value;

                    z++;
                }

                r = PeriodCorrelation(a.Timestamp, dataA, dataB);
            }
            else
            {
                r = new(Timestamp: a.Timestamp);
            }

            results.Add(r);
        }

        return results;
    }

    /// <summary>
    /// Calculates the correlation for a given period.
    /// </summary>
    /// <param name="timestamp">Timestamp of the result.</param>
    /// <param name="dataA">Data series A.</param>
    /// <param name="dataB">Data series B.</param>
    /// <returns>A <see cref="CorrResult"/> containing the correlation calculation result for the given period.</returns>
    internal static CorrResult PeriodCorrelation(
        DateTime timestamp,
        ReadOnlySpan<double> dataA,
        ReadOnlySpan<double> dataB)
    {
        (double varA, double varB, double cov) = PeriodCovariance(dataA, dataB);
        double divisor = Math.Sqrt(varA * varB);

        double? corr = divisor == 0
            ? null
            : Math.Clamp(cov / divisor, -1, 1).NaN2Null();

        return new(
            Timestamp: timestamp,
            VarianceA: varA.NaN2Null(),
            VarianceB: varB.NaN2Null(),
            Covariance: cov.NaN2Null(),
            Correlation: corr,
            RSquared: corr * corr);
    }

    /// <summary>
    /// Calculates the variances and covariance for a given period.
    /// </summary>
    /// <param name="dataA">Data series A.</param>
    /// <param name="dataB">Data series B.</param>
    /// <returns>The variance of each series and their covariance.</returns>
    /// <remarks>
    /// Sums deviations from each average in a second pass. The average of the squares minus
    /// the square of the average loses most of its digits when a series barely moves.
    /// </remarks>
    internal static (double VarianceA, double VarianceB, double Covariance) PeriodCovariance(
        ReadOnlySpan<double> dataA,
        ReadOnlySpan<double> dataB)
    {
        int length = dataA.Length;
        double sumA = 0;
        double sumB = 0;

        for (int i = 0; i < length; i++)
        {
            sumA += dataA[i];
            sumB += dataB[i];
        }

        double avgA = Numerical.AreEqual(dataA) ? dataA[0] : sumA / length;
        double avgB = Numerical.AreEqual(dataB) ? dataB[0] : sumB / length;

        double sumSqA = 0;
        double sumSqB = 0;
        double sumAb = 0;

        for (int i = 0; i < length; i++)
        {
            double devA = dataA[i] - avgA;
            double devB = dataB[i] - avgB;

            sumSqA += devA * devA;
            sumSqB += devB * devB;
            sumAb += devA * devB;
        }

        return (sumSqA / length, sumSqB / length, sumAb / length);
    }
}
