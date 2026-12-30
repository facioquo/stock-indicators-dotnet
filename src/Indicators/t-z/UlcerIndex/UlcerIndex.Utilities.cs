namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Ulcer Index indicator.
/// </summary>
public static partial class UlcerIndex
{
    /// <summary>
    /// Validates the parameters for the Ulcer Index calculation.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are less than or equal to 0.</exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for Ulcer Index.");
        }
    }

    /// <summary>
    /// Ulcer Index of the <paramref name="lookbackPeriods"/> values ending at <paramref name="endIndex"/>.
    /// </summary>
    /// <param name="source">Time-series values.</param>
    /// <param name="endIndex">Index of the last value in the window.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>The Ulcer Index, NaN when incalculable.</returns>
    internal static double Increment(
        IReadOnlyList<IReusable> source, int endIndex, int lookbackPeriods)
    {
        double maxValue = 0;
        double sumSquared = 0;

        for (int p = endIndex + 1 - lookbackPeriods; p <= endIndex; p++)
        {
            sumSquared += SquaredDrawdown(source[p].Value, ref maxValue);
        }

        return Math.Sqrt(sumSquared / lookbackPeriods);
    }

    /// <summary>
    /// Ulcer Index of a full lookback window.
    /// </summary>
    /// <param name="window">The full lookback window, oldest first.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>The Ulcer Index, NaN when incalculable.</returns>
    internal static double Increment(
        RollingWindow<double> window, int lookbackPeriods)
    {
        double maxValue = 0;
        double sumSquared = 0;

        foreach (double value in window)
        {
            sumSquared += SquaredDrawdown(value, ref maxValue);
        }

        return Math.Sqrt(sumSquared / lookbackPeriods);
    }

    /// <summary>
    /// Squared percent drawdown of a value from the running maximum of the window so far.
    /// </summary>
    /// <param name="value">Value for the period.</param>
    /// <param name="maxValue">Running maximum, raised to <paramref name="value"/> when it is higher.</param>
    /// <returns>The squared percent drawdown.</returns>
    private static double SquaredDrawdown(double value, ref double maxValue)
    {
        if (value > maxValue)
        {
            maxValue = value;
        }

        double percentDrawdown = maxValue == 0 ? double.NaN
            : 100 * ((value - maxValue) / maxValue);

        return percentDrawdown * percentDrawdown;
    }
}
