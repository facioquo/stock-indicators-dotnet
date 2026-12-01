namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for generating Renko chart series.
/// </summary>
public static partial class Renko
{
    /// <summary>
    /// Converts a list of bars to a list of Renko chart results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="brickSize">Size of each Renko brick.</param>
    /// <param name="endType">Price candle end type to use as the brick threshold.</param>
    /// <returns>A list of Renko chart results.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    public static IReadOnlyList<RenkoResult> ToRenko(
        this IReadOnlyList<IBar> bars,
        decimal brickSize,
        EndType endType = EndType.Close)
    {
        ArgumentNullException.ThrowIfNull(bars);
        Validate(brickSize);

        List<RenkoResult> results = [with(bars.Count)];
        RenkoState state = new(brickSize, endType);

        for (int i = 0; i < bars.Count; i++)
        {
            state.Increment(bars[i], results);
        }

        return results;
    }
}
