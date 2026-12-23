namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Williams Alligator indicator.
/// </summary>
public static partial class Alligator
{
    /// <summary>
    /// Calculates the Williams Alligator indicator for a series of data.
    /// </summary>
    /// <param name="source">Time-series values to transform.</param>
    /// <param name="jawPeriods">Lookback periods for the Jaw line.</param>
    /// <param name="jawOffset">Offset periods for the Jaw line.</param>
    /// <param name="teethPeriods">Lookback periods for the Teeth line.</param>
    /// <param name="teethOffset">Offset periods for the Teeth line.</param>
    /// <param name="lipsPeriods">Lookback periods for the Lips line.</param>
    /// <param name="lipsOffset">Offset periods for the Lips line.</param>
    /// <returns>Time series of Alligator values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Invalid parameter value provided.
    /// </exception>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static IReadOnlyList<AlligatorResult> ToAlligator(
        this IReadOnlyList<IReusable> source,
        int jawPeriods = 13,
        int jawOffset = 8,
        int teethPeriods = 8,
        int teethOffset = 5,
        int lipsPeriods = 5,
        int lipsOffset = 3)
    {
        // check parameter arguments
        ArgumentNullException.ThrowIfNull(source);
        Validate(
            jawPeriods,
            jawOffset,
            teethPeriods,
            teethOffset,
            lipsPeriods,
            lipsOffset);

        // prefer HL2 when the source is an IReadOnlyList<IBar>
        bool isBarList = source is IReadOnlyList<IBar>;

        // initialize
        int length = source.Count;
        double[] values = new double[length];
        List<AlligatorResult> results = [with(length)];

        double prevJaw = double.NaN;
        double prevTeeth = double.NaN;
        double prevLips = double.NaN;

        // roll through source values
        for (int i = 0; i < length; i++)
        {
            IReusable s = source[i];
            values[i] = isBarList ? s.Hl2OrValue() : s.Value;

            double jaw = double.NaN;
            double lips = double.NaN;
            double teeth = double.NaN;

            // calculate alligator's jaw, when in range
            if (i >= jawPeriods + jawOffset - 1)
            {
                // first/reset value: calculate SMA
                if (double.IsNaN(prevJaw))
                {
                    double sum = 0;
                    for (int p = i - jawPeriods - jawOffset + 1; p <= i - jawOffset; p++)
                    {
                        sum += values[p];
                    }

                    jaw = sum / jawPeriods;
                }

                // remaining values: SMMA
                else
                {
                    jaw = Smma.Increment(jawPeriods, prevJaw, values[i - jawOffset]);
                }
            }

            // calculate alligator's teeth, when in range
            if (i >= teethPeriods + teethOffset - 1)
            {
                // first/reset value: calculate SMA
                if (double.IsNaN(prevTeeth))
                {
                    double sum = 0;
                    for (int p = i - teethPeriods - teethOffset + 1; p <= i - teethOffset; p++)
                    {
                        sum += values[p];
                    }

                    teeth = sum / teethPeriods;
                }

                // remaining values: SMMA
                else
                {
                    teeth = Smma.Increment(teethPeriods, prevTeeth, values[i - teethOffset]);
                }
            }

            // calculate alligator's lips, when in range
            if (i >= lipsPeriods + lipsOffset - 1)
            {
                // first/reset value: calculate SMA
                if (double.IsNaN(prevLips))
                {
                    double sum = 0;
                    for (int p = i - lipsPeriods - lipsOffset + 1; p <= i - lipsOffset; p++)
                    {
                        sum += values[p];
                    }

                    lips = sum / lipsPeriods;
                }

                // remaining values: SMMA
                else
                {
                    lips = Smma.Increment(lipsPeriods, prevLips, values[i - lipsOffset]);
                }
            }

            // result
            results.Add(new AlligatorResult(
                s.Timestamp,
                jaw.NaN2Null(),
                teeth.NaN2Null(),
                lips.NaN2Null()));

            prevJaw = jaw;
            prevTeeth = teeth;
            prevLips = lips;
        }

        return results;
    }
}
