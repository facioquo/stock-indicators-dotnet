namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for Williams Fractal calculations.
/// </summary>
public static partial class Fractal
{
    /// <summary>
    /// Removes empty (null) periods from the Fractal results.
    /// </summary>
    /// <inheritdoc cref="ReusableExtensions.Condense{T}(IReadOnlyList{T})"/>
    public static IReadOnlyList<FractalResult> Condense(
        this IReadOnlyList<FractalResult> results)
    {
        List<FractalResult> resultsList = results
            .ToList();

        resultsList
            .RemoveAll(match:
                static x => x.FractalBull is null && x.FractalBear is null);

        return resultsList.ToSortedList();
    }

    /// <summary>
    /// Evaluates the bar at <paramref name="i"/> against its wings.
    /// </summary>
    /// <param name="bars">Bars holding the full left and right wings of <paramref name="i"/>.</param>
    /// <param name="i">Index of the center bar.</param>
    /// <param name="leftSpan">Number of wing bars before the center.</param>
    /// <param name="rightSpan">Number of wing bars after the center.</param>
    /// <param name="endType">Type of price to compare.</param>
    /// <returns>The bear (high) and bull (low) fractal values, each null when not a fractal.</returns>
    internal static (decimal? bear, decimal? bull) Evaluate(
        IReadOnlyList<IBar> bars,
        int i,
        int leftSpan,
        int rightSpan,
        EndType endType)
    {
        IBar center = bars[i];
        decimal evalHigh = endType == EndType.Close ? center.Close : center.High;
        decimal evalLow = endType == EndType.Close ? center.Close : center.Low;
        bool isHigh = true;
        bool isLow = true;

        for (int p = i - leftSpan; p <= i + rightSpan; p++)
        {
            if (p == i)
            {
                continue;
            }

            IBar wing = bars[p];

            if (evalHigh <= (endType == EndType.Close ? wing.Close : wing.High))
            {
                isHigh = false;
            }

            if (evalLow >= (endType == EndType.Close ? wing.Close : wing.Low))
            {
                isLow = false;
            }
        }

        return (isHigh ? evalHigh : null, isLow ? evalLow : null);
    }

    /// <summary>
    /// Validates the window span for Fractal calculations.
    /// </summary>
    /// <param name="windowSpan">Number of periods to look back and forward for the calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the window span is less than 2.
    /// </exception>
    internal static void Validate(
        int windowSpan)
    {
        // check parameter arguments
        if (windowSpan < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(windowSpan), windowSpan,
                "Window span must be at least 2 for Fractal.");
        }
    }
}
