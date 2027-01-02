namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the WMA (Weighted Moving Average) indicator.
/// </summary>
public static partial class Wma
{
    // parameter validation
    /// <summary>
    /// Validates the parameters for the WMA calculation.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the lookback periods are less than or equal to 0.
    /// </exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        // check parameter arguments
        if (lookbackPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 0 for WMA.");
        }
    }

    /// <summary>
    /// Calculates a weighted moving average of a whole window.
    /// </summary>
    /// <param name="window">Values to average, oldest first.</param>
    /// <param name="divisor">Sum of the weights, n(n+1)/2 for n values.</param>
    /// <returns>Weighted moving average, or <see cref="double.NaN"/> if the window holds one.</returns>
    internal static double Average(ReadOnlySpan<double> window, double divisor)
    {
        double wma = 0d;

        // dividing each term, not the sum, keeps the rounding of the static series
        for (int i = 0; i < window.Length; i++)
        {
            wma += window[i] * (i + 1) / divisor;
        }

        return wma;
    }

    /// <summary>
    /// Adds the newest value to the window and calculates its weighted moving average.
    /// </summary>
    /// <param name="window">Window of the latest values, with a capacity of <paramref name="lookbackPeriods"/>.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="divisor">Sum of the weights, n(n+1)/2 for n periods.</param>
    /// <param name="value">Newest value.</param>
    /// <returns>Weighted moving average, or <see cref="double.NaN"/> until the window is full.</returns>
    internal static double Increment(
        RollingWindow<double> window,
        int lookbackPeriods,
        double divisor,
        double value)
    {
        window.Add(value);

        return window.Count == lookbackPeriods
            ? Average(window.Span, divisor)
            : double.NaN;
    }

    /// <summary>
    /// Calculates a weighted moving average for the specified index using reusable source values.
    /// </summary>
    /// <typeparam name="T">Reusable type within the source list.</typeparam>
    /// <param name="source">Source list of reusable values.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="endIndex">Ending index (inclusive) for the calculation.</param>
    /// <returns>Weighted moving average, or <see cref="double.NaN"/> if insufficient data is present.</returns>
    internal static double Increment<T>(
        IReadOnlyList<T> source,
        int lookbackPeriods,
        int endIndex)
        where T : IReusable
    {
        ArgumentNullException.ThrowIfNull(source);

        if (endIndex < lookbackPeriods - 1 || endIndex >= source.Count)
        {
            return double.NaN;
        }

        double divisor = (double)lookbackPeriods * (lookbackPeriods + 1) / 2d;

        double wma = 0d;
        int weight = 1;

        for (int i = endIndex - lookbackPeriods + 1; i <= endIndex; i++)
        {
            double value = source[i].Value;
            if (double.IsNaN(value))
            {
                return double.NaN;
            }

            wma += value * weight / divisor;
            weight++;
        }

        return wma;
    }
}
