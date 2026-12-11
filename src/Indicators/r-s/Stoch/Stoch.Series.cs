namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Stochastic Oscillator indicator.
/// </summary>
public static partial class Stoch
{
    /// <summary>
    /// Calculates the Stochastic Oscillator for a series of bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Lookback period for the oscillator.</param>
    /// <param name="signalPeriods">Signal period for the oscillator.</param>
    /// <param name="smoothPeriods">Smoothing period for the oscillator.</param>
    /// <returns>A list of StochResult containing the oscillator values.</returns>
    public static IReadOnlyList<StochResult> ToStoch(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods)
        => bars.ToStoch(
            lookbackPeriods, signalPeriods, smoothPeriods,
            kFactor: 3, dFactor: 2, movingAverageType: MaType.SMA);

    /// <summary>
    /// Calculates the Stochastic Oscillator for a series of bars with specified factors and moving average type.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Lookback period for the oscillator.</param>
    /// <param name="signalPeriods">Signal period for the oscillator.</param>
    /// <param name="smoothPeriods">Smoothing period for the oscillator.</param>
    /// <param name="kFactor">Factor for the %K line.</param>
    /// <param name="dFactor">Factor for the %D line.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <returns>A list of StochResult containing the oscillator values.</returns>
    public static IReadOnlyList<StochResult> ToStoch(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14,
        int signalPeriods = 3,
        int smoothPeriods = 3,
        double kFactor = 3,
        double dFactor = 2,
        MaType movingAverageType = MaType.SMA)
        => bars
            .ToBarDList()
            .CalcStoch(
                lookbackPeriods,
                signalPeriods,
                smoothPeriods,
                kFactor,
                dFactor,
                movingAverageType);

    /// <summary>
    /// Creates a buffer list for Stochastic Oscillator calculations.
    /// </summary>
    /// <param name="bars">List of bars to process.</param>
    /// <param name="lookbackPeriods">Lookback period for the oscillator.</param>
    /// <param name="signalPeriods">Signal period for the oscillator.</param>
    /// <param name="smoothPeriods">Smoothing period for the oscillator.</param>
    /// <returns>A StochList instance initialized with the provided bars.</returns>
    public static StochList ToStochList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods)
        => bars.ToStochList(
            lookbackPeriods, signalPeriods, smoothPeriods,
            kFactor: 3, dFactor: 2, movingAverageType: MaType.SMA);

    /// <summary>
    /// Creates a buffer list for Stochastic Oscillator calculations with extended parameters.
    /// </summary>
    /// <param name="bars">List of bars to process.</param>
    /// <param name="lookbackPeriods">Lookback period for the oscillator.</param>
    /// <param name="signalPeriods">Signal period for the oscillator.</param>
    /// <param name="smoothPeriods">Smoothing period for the oscillator.</param>
    /// <param name="kFactor">Factor for the %K line.</param>
    /// <param name="dFactor">Factor for the %D line.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <returns>A StochList instance initialized with the provided bars and extended parameters.</returns>
    public static StochList ToStochList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14,
        int signalPeriods = 3,
        int smoothPeriods = 3,
        double kFactor = 3,
        double dFactor = 2,
        MaType movingAverageType = MaType.SMA)
        => new(lookbackPeriods, signalPeriods, smoothPeriods, kFactor, dFactor, movingAverageType) { bars };

    /// <summary>
    /// Calculates the Stochastic Oscillator for a series of bars.
    /// </summary>
    /// <param name="bars">Source list of bars.</param>
    /// <param name="lookbackPeriods">Lookback period for the oscillator.</param>
    /// <param name="signalPeriods">Signal period for the oscillator.</param>
    /// <param name="smoothPeriods">Smoothing period for the oscillator.</param>
    /// <param name="kFactor">Factor for the %K line.</param>
    /// <param name="dFactor">Factor for the %D line.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <returns>A list of StochResult containing the oscillator values.</returns>
    internal static List<StochResult> CalcStoch(
        this List<BarD> bars,
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods,
        double kFactor,
        double dFactor,
        MaType movingAverageType)
    {
        Validate(
            lookbackPeriods, signalPeriods, smoothPeriods,
            kFactor, dFactor, movingAverageType);

        int length = bars.Count;
        List<StochResult> results = [with(length)];
        StochState state = new(lookbackPeriods, signalPeriods, smoothPeriods, movingAverageType);

        for (int i = 0; i < length; i++)
        {
            BarD q = bars[i];
            (double oscillator, double signal) = state.Increment(q.High, q.Low, q.Close);

            results.Add(new(
                Timestamp: q.Timestamp,
                Oscillator: oscillator.NaN2Null(),
                Signal: signal.NaN2Null(),
                PercentJ: ((kFactor * oscillator) - (dFactor * signal)).NaN2Null()));
        }

        return results;
    }
}
