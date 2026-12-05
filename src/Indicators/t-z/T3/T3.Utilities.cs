namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the T3 moving average indicator.
/// </summary>
public static partial class T3
{
    /// <summary>
    /// Calculates the T3 coefficients for a volume factor.
    /// </summary>
    /// <param name="volumeFactor">Volume factor.</param>
    /// <returns>Coefficients applied to the third through sixth EMA layers.</returns>
    internal static (double c1, double c2, double c3, double c4) Coefficients(double volumeFactor)
    {
        double a = volumeFactor;
        return (
            -a * a * a,
            (3 * a * a) + (3 * a * a * a),
            (-6 * a * a) - (3 * a) - (3 * a * a * a),
            1 + (3 * a) + (a * a * a) + (3 * a * a));
    }

    /// <summary>
    /// Advances the six EMA layers by one period.
    /// </summary>
    /// <param name="t3">T3 settings.</param>
    /// <param name="timestamp">Timestamp of the period.</param>
    /// <param name="value">Value for the period.</param>
    /// <param name="prior">Result for the prior period, or <see langword="null"/> for the first.</param>
    /// <returns>T3 result that carries its EMA layers for the next period.</returns>
    internal static T3Result Increment(
        this IT3 t3,
        DateTime timestamp,
        double value,
        T3Result? prior)
    {
        double ema1;
        double ema2;
        double ema3;
        double ema4;
        double ema5;
        double ema6;

        // re/seed at the first value or after a NaN gap
        if (prior is null || double.IsNaN(prior.Ema6))
        {
            ema1 = ema2 = ema3 = ema4 = ema5 = ema6 = value;
        }
        else
        {
            double k = t3.K;
            ema1 = Ema.Increment(k, prior.Ema1, value);
            ema2 = Ema.Increment(k, prior.Ema2, ema1);
            ema3 = Ema.Increment(k, prior.Ema3, ema2);
            ema4 = Ema.Increment(k, prior.Ema4, ema3);
            ema5 = Ema.Increment(k, prior.Ema5, ema4);
            ema6 = Ema.Increment(k, prior.Ema6, ema5);
        }

        double result = (t3.C1 * ema6) + (t3.C2 * ema5) + (t3.C3 * ema4) + (t3.C4 * ema3);

        return new T3Result(timestamp, result.NaN2Null()) {
            Ema1 = ema1,
            Ema2 = ema2,
            Ema3 = ema3,
            Ema4 = ema4,
            Ema5 = ema5,
            Ema6 = ema6
        };
    }

    /// <summary>
    /// Validates the parameters for the T3 calculation.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="volumeFactor">Volume factor.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods or volume factor are less than or equal to 0.</exception>
    internal static void Validate(
        int lookbackPeriods,
        double volumeFactor)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for T3.");
        }

        if (volumeFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(volumeFactor), volumeFactor,
                "Volume Factor must be greater than 0 for T3.");
        }
    }
}
