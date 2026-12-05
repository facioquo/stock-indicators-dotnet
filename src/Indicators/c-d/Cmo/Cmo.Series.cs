namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Chande Momentum Oscillator (CMO) on a series of bars indicator.
/// </summary>
public static partial class Cmo
{
    /// <summary>
    /// Calculates the Chande Momentum Oscillator (CMO) for a series of bars.
    /// </summary>
    /// <param name="source">Source list of bars.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A read-only list of <see cref="CmoResult"/> containing the CMO calculation results.</returns>
    public static IReadOnlyList<CmoResult> ToCmo(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 14)
    {
        ArgumentNullException.ThrowIfNull(source);
        Validate(lookbackPeriods);

        int length = source.Count;
        List<CmoResult> results = [with(length)];
        Queue<double> changes = new(lookbackPeriods);

        for (int i = 0; i < length; i++)
        {
            IReusable s = source[i];

            double cmo = i > 0
                ? Increment(changes, lookbackPeriods, s.Value - source[i - 1].Value)
                : double.NaN;

            results.Add(new(
                Timestamp: s.Timestamp,
                Cmo: cmo.NaN2Null()));
        }

        return results;
    }
}
