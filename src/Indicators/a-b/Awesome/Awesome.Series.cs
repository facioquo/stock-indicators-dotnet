namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Awesome Oscillator indicator.
/// </summary>
public static partial class Awesome
{
    /// <summary>
    /// Calculates the Awesome Oscillator for a series of data.
    /// </summary>
    /// <param name="source">Source data.</param>
    /// <param name="fastPeriods">Number of periods for the fast moving average. Default is 5.</param>
    /// <param name="slowPeriods">Number of periods for the slow moving average. Default is 34.</param>
    /// <returns>A list of Awesome Oscillator results.</returns>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static IReadOnlyList<AwesomeResult> ToAwesome(
        this IReadOnlyList<IReusable> source,
        int fastPeriods = 5,
        int slowPeriods = 34)
    {
        Validate(fastPeriods, slowPeriods);

        // prefer HL2 when IBar
        IReadOnlyList<IReusable> values
            = source.ToPreferredList(CandlePart.HL2);

        int length = values.Count;
        List<AwesomeResult> results = [with(length)];
        RollingWindow<double> window = new(slowPeriods);

        for (int i = 0; i < length; i++)
        {
            IReusable s = values[i];
            results.Add(Increment(window, fastPeriods, slowPeriods, s.Timestamp, s.Value));
        }

        return results;
    }
}
