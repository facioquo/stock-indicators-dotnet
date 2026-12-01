namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Chaikin Oscillator state shared by the buffer list and the stream hub.
/// Each EMA of ADL seeds as an SMA once its window fills, as in the static series.
/// </summary>
internal sealed class ChaikinOscState
{
    private readonly int _fastPeriods;
    private readonly int _slowPeriods;
    private readonly double _fastK;
    private readonly double _slowK;

    private readonly Queue<double> _fastAdls;
    private readonly Queue<double> _slowAdls;

    private double _adl;
    private double _fastEma;
    private double _slowEma;

    internal ChaikinOscState(int fastPeriods, int slowPeriods)
    {
        _fastPeriods = fastPeriods;
        _slowPeriods = slowPeriods;
        _fastK = 2d / (fastPeriods + 1);
        _slowK = 2d / (slowPeriods + 1);

        _fastAdls = new(fastPeriods);
        _slowAdls = new(slowPeriods);

        Reset();
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="bar">Next bar, in time order.</param>
    /// <returns>Chaikin Oscillator result for the bar.</returns>
    internal ChaikinOscResult Increment(IBar bar)
    {
        double mfm = Adl.MoneyFlowMultiplier(
            (double)bar.High, (double)bar.Low, (double)bar.Close);
        double mfv = mfm * (double)bar.Volume;
        _adl = mfv + _adl;

        _fastAdls.Update(_fastPeriods, _adl);
        _slowAdls.Update(_slowPeriods, _adl);

        _fastEma = double.IsNaN(_fastEma)
            ? _fastAdls.Average(_fastPeriods)
            : Ema.Increment(_fastK, _fastEma, _adl);

        _slowEma = double.IsNaN(_slowEma)
            ? _slowAdls.Average(_slowPeriods)
            : Ema.Increment(_slowK, _slowEma, _adl);

        return new ChaikinOscResult(
            Timestamp: bar.Timestamp,
            MoneyFlowMultiplier: mfm,
            MoneyFlowVolume: mfv,
            Adl: _adl,
            Oscillator: (_fastEma - _slowEma).NaN2Null(),
            FastEma: _fastEma.NaN2Null(),
            SlowEma: _slowEma.NaN2Null());
    }

    /// <summary>
    /// Restores the state as it was after a prior result. Restore the last
    /// slow-period results, oldest first, so both seed windows refill.
    /// </summary>
    /// <param name="prior">Result to restore from.</param>
    internal void Restore(ChaikinOscResult prior)
    {
        _adl = prior.Adl.Null2NaN();
        _fastEma = prior.FastEma.Null2NaN();
        _slowEma = prior.SlowEma.Null2NaN();

        _fastAdls.Update(_fastPeriods, _adl);
        _slowAdls.Update(_slowPeriods, _adl);
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _fastAdls.Clear();
        _slowAdls.Clear();

        _adl = 0;
        _fastEma = double.NaN;
        _slowEma = double.NaN;
    }
}
