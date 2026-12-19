namespace FacioQuo.Stock.Indicators;

public static partial class Awesome
{
    /// <summary>
    /// parameter validation
    /// </summary>
    /// <param name="fastPeriods">Number of periods for the fast moving average</param>
    /// <param name="slowPeriods">Number of periods for the slow moving average</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is out of the valid range</exception>
    internal static void Validate(
        int fastPeriods,
        int slowPeriods)
    {
        // check parameter arguments
        if (fastPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fastPeriods), fastPeriods,
                "Fast periods must be greater than 0 for Awesome Oscillator.");
        }

        if (slowPeriods <= fastPeriods)
        {
            throw new ArgumentOutOfRangeException(nameof(slowPeriods), slowPeriods,
                "Slow periods must be larger than Fast Periods for Awesome Oscillator.");
        }
    }

    /// <summary>
    /// Adds a value to the slow window and calculates the oscillator.
    /// </summary>
    /// <param name="window">Values of the slow window, updated in place.</param>
    /// <param name="fastPeriods">Number of periods in the fast moving average.</param>
    /// <param name="slowPeriods">Number of periods in the slow moving average.</param>
    /// <param name="timestamp">Timestamp of the period.</param>
    /// <param name="value">Current value, HL2 for bars.</param>
    /// <returns>Awesome Oscillator result for the period.</returns>
    internal static AwesomeResult Increment(
        RollingWindow<double> window,
        int fastPeriods,
        int slowPeriods,
        DateTime timestamp,
        double value)
    {
        window.Add(value);

        if (window.Count < slowPeriods)
        {
            return new AwesomeResult(timestamp, null, null);
        }

        double sumSlow = 0;
        double sumFast = 0;
        ReadOnlySpan<double> values = window.Span;
        int fastStart = slowPeriods - fastPeriods;

        for (int p = 0; p < values.Length; p++)
        {
            double v = values[p];
            sumSlow += v;

            if (p >= fastStart)
            {
                sumFast += v;
            }
        }

        double? oscillator = ((sumFast / fastPeriods) - (sumSlow / slowPeriods)).NaN2Null();

        return new AwesomeResult(
            Timestamp: timestamp,
            Oscillator: oscillator,
            Normalized: value != 0 ? 100 * oscillator / value : null);
    }
}
