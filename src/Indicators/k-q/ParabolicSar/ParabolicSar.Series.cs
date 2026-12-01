namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Parabolic SAR for a series of bars indicator.
/// </summary>
public static partial class ParabolicSar
{
    /// <summary>
    /// Converts a list of bars to Parabolic SAR results.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="accelerationStep">Acceleration step for the SAR calculation. Default is 0.02.</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor for the SAR calculation. Default is 0.2.</param>
    /// <returns>A list of <see cref="ParabolicSarResult"/> containing the SAR values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the acceleration step or maximum acceleration factor are out of range.</exception>
    public static IReadOnlyList<ParabolicSarResult> ToParabolicSar(
        this IReadOnlyList<IBar> bars,
        double accelerationStep = 0.02,
        double maxAccelerationFactor = 0.2)

        => bars
            .ToBarDList()
            .CalcParabolicSar(
                accelerationStep,
                maxAccelerationFactor,
                accelerationStep);

    /// <summary>
    /// Gets the Parabolic SAR results for a list of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="accelerationStep">Acceleration step for the SAR calculation.</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor for the SAR calculation.</param>
    /// <param name="initialFactor">Initial acceleration factor for the SAR calculation.</param>
    /// <returns>A list of <see cref="ParabolicSarResult"/> containing the SAR values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the acceleration step, maximum acceleration factor, or initial factor are out of range.</exception>
    public static IReadOnlyList<ParabolicSarResult> ToParabolicSar(
        this IReadOnlyList<IBar> bars,
        double accelerationStep,
        double maxAccelerationFactor,
        double initialFactor)
        => bars
            .ToBarDList()
            .CalcParabolicSar(
                accelerationStep,
                maxAccelerationFactor,
                initialFactor);

    private static List<ParabolicSarResult> CalcParabolicSar(
        this List<BarD> bars,
        double accelerationStep,
        double maxAccelerationFactor,
        double initialFactor)
    {
        Validate(accelerationStep, maxAccelerationFactor, initialFactor);

        int length = bars.Count;
        List<ParabolicSarResult> results = [with(length)];
        ParabolicSarState state = new(accelerationStep, maxAccelerationFactor, initialFactor);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];
            (double sar, bool? isReversal) = state.Increment(q.High, q.Low);
            results.Add(new(q.Timestamp, sar.NaN2Null(), isReversal));
        }

        return results;
    }
}
