namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental KVO state shared by the buffer list and the stream hub.
/// The stream hub also writes it to rollback and state snapshots.
/// </summary>
/// <param name="PrevHlc">Prior trend basis: high + low + close.</param>
/// <param name="PrevTrend">Prior trend direction, 1 or -1.</param>
/// <param name="PrevDm">Prior daily measurement: high - low.</param>
/// <param name="PrevCm">Prior cumulative measurement.</param>
/// <param name="PrevVfFastEma">Fast EMA of volume force.</param>
/// <param name="PrevVfSlowEma">Slow EMA of volume force.</param>
/// <param name="SumVf">Running sum of volume force that seeds each EMA.</param>
/// <param name="Periods">Periods seen, which gates each warmup so a pruned stream cache does not stall it.</param>
internal readonly record struct KvoState(
    double PrevHlc,
    double PrevTrend,
    double PrevDm,
    double PrevCm,
    double PrevVfFastEma,
    double PrevVfSlowEma,
    double SumVf,
    int Periods = 0)
{
    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="bar">Bar for the period.</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <param name="kFast">Fast EMA smoothing factor.</param>
    /// <param name="kSlow">Slow EMA smoothing factor.</param>
    /// <returns>State after the period; its EMAs give the oscillator from period index slowPeriods + 1.</returns>
    internal KvoState Increment(
        IBar bar, int fastPeriods, int slowPeriods, double kFast, double kSlow)
        => Step(Periods, bar, fastPeriods, slowPeriods, kFast, kSlow)
            with { Periods = Periods == int.MaxValue ? Periods : Periods + 1 };

    private KvoState Step(
        int i, IBar bar, int fastPeriods, int slowPeriods, double kFast, double kSlow)
    {
        double high = (double)bar.High;
        double low = (double)bar.Low;
        double close = (double)bar.Close;
        double volume = (double)bar.Volume;

        double hlc = high + low + close;
        double dm = high - low;

        if (i == 0)
        {
            return this with { PrevHlc = hlc };
        }

        double trend = Numerical.ComparePriceSums(hlc, PrevHlc) > 0 ? 1 : -1;

        if (i == 1)
        {
            return this with { PrevHlc = hlc, PrevTrend = trend, PrevDm = dm, PrevCm = 0 };
        }

        double cm = trend == PrevTrend
            ? PrevCm + dm
            : PrevDm + dm;

        double vf = dm == cm || volume == 0 ? 0
            : dm == 0 ? volume * 2d * trend * 100d
            : cm != 0 ? volume * Math.Abs(2d * ((dm / cm) - 1)) * trend * 100d
            : 0;

        double sumVf = SumVf + vf;

        double vfFastEma
            = i > fastPeriods + 1 ? (vf * kFast) + (PrevVfFastEma * (1 - kFast))
            : i == fastPeriods + 1 ? sumVf / fastPeriods
            : 0;

        double vfSlowEma
            = i > slowPeriods + 1 ? (vf * kSlow) + (PrevVfSlowEma * (1 - kSlow))
            : i == slowPeriods + 1 ? sumVf / slowPeriods
            : 0;

        return new KvoState(hlc, trend, dm, cm, vfFastEma, vfSlowEma, sumVf);
    }
}
