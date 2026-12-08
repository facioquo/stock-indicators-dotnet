namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Fractal Chaos Bands (FCB) calculations.
/// </summary>
public static partial class Fcb
{
    /// <summary>
    /// Removes empty (null) periods from the FCB results.
    /// </summary>
    /// <inheritdoc cref="ReusableExtensions.Condense{T}(IReadOnlyList{T})"/>
    public static IReadOnlyList<FcbResult> Condense(
        this IReadOnlyList<FcbResult> results)
    {
        List<FcbResult> resultsList = results
            .ToList();

        resultsList
            .RemoveAll(match:
                static x => x.UpperBand is null && x.LowerBand is null);

        return resultsList.ToSortedList();
    }

    /// <summary>
    /// Removes the leading Fractal Chaos Bands results that have no calculated value.
    /// </summary>
    /// <param name="results">Fractal Chaos Bands results to evaluate.</param>
    /// <returns>Fractal Chaos Bands results with the warmup periods removed.</returns>
    public static IReadOnlyList<FcbResult> RemoveWarmupPeriods(
        this IReadOnlyList<FcbResult> results)
        => results.RemoveBeforeFirstValue(static x => x.UpperBand != null || x.LowerBand != null);

    /// <summary>
    /// Moves a band to the bar at <paramref name="fractalIndex"/> when that bar is a fractal
    /// within <paramref name="windowSpan"/> bars on each side.
    /// </summary>
    /// <param name="bars">Bars that hold the full window around the candidate.</param>
    /// <param name="fractalIndex">Index of the candidate fractal bar.</param>
    /// <param name="windowSpan">Bars on each side of the candidate.</param>
    /// <param name="upperLine">Upper band, moved to a bearish fractal's high.</param>
    /// <param name="lowerLine">Lower band, moved to a bullish fractal's low.</param>
    internal static void UpdateBands(
        IReadOnlyList<IBar> bars,
        int fractalIndex,
        int windowSpan,
        ref decimal? upperLine,
        ref decimal? lowerLine)
    {
        IBar fractalBar = bars[fractalIndex];
        bool isBearish = true;
        bool isBullish = true;

        decimal fractalHigh = fractalBar.High;
        decimal fractalLow = fractalBar.Low;

        // stop at the first neighbor that rules out both fractals
        for (int p = fractalIndex - windowSpan; p <= fractalIndex + windowSpan && (isBearish || isBullish); p++)
        {
            if (p == fractalIndex)
            {
                continue;
            }

            IBar bar = bars[p];
            isBearish = isBearish && bar.High < fractalHigh;
            isBullish = isBullish && bar.Low > fractalLow;
        }

        if (isBearish)
        {
            upperLine = fractalHigh;
        }

        if (isBullish)
        {
            lowerLine = fractalLow;
        }
    }

    /// <summary>
    /// Validates the window span for FCB calculations.
    /// </summary>
    /// <param name="windowSpan">Window span for the calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the window span is less than 2.
    /// </exception>
    internal static void Validate(
        int windowSpan)
    {
        if (windowSpan < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(windowSpan), windowSpan,
                "Window span must be at least 2 for FCB.");
        }
    }
}
