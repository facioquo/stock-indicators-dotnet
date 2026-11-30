namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Rate of Change (ROC) indicator.
/// </summary>
public static partial class Roc
{
    /// <summary>
    /// Converts a list of reusable values to a list of ROC results.
    /// </summary>
    /// <param name="source">List of reusable values.</param>
    /// <param name="lookbackPeriods">Number of periods to look back for the ROC calculation.</param>
    /// <returns>A list of ROC results.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public static IReadOnlyList<RocResult> ToRoc(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 14)
    {
        ArgumentNullException.ThrowIfNull(source);
        Validate(lookbackPeriods);

        int length = source.Count;
        List<RocResult> results = [with(length)];

        for (int i = 0; i < length; i++)
        {
            IReusable s = source[i];

            results.Add(Increment(
                s.Timestamp,
                s.Value,
                i >= lookbackPeriods ? source[i - lookbackPeriods].Value : double.NaN));
        }

        return results;
    }
}
