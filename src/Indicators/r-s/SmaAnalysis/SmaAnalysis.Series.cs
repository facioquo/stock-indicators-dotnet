namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Simple Moving Average (SMA) with extended analysis indicator.
/// </summary>
public static partial class SmaAnalysis
{
    /// <summary>
    /// Converts a source list to a list of SMA analysis results.
    /// </summary>
    /// <param name="source">Source list to analyze.</param>
    /// <param name="lookbackPeriods">Number of periods to look back for the SMA calculation.</param>
    /// <returns>A read-only list of SMA analysis results.</returns>
    public static IReadOnlyList<SmaAnalysisResult> ToSmaAnalysis(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods)
    {
        // check parameter arguments
        ArgumentNullException.ThrowIfNull(source);
        Sma.Validate(lookbackPeriods);

        // initialize
        int length = source.Count;
        List<SmaAnalysisResult> results = [with(length)];
        Queue<double> buffer = new(lookbackPeriods);

        // roll through source values
        for (int i = 0; i < length; i++)
        {
            IReusable s = source[i];

            buffer.Update(lookbackPeriods, s.Value);
            results.Add(Increment(s.Timestamp, buffer, lookbackPeriods));
        }

        return results;
    }
}
