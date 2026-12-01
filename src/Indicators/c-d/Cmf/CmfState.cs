namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental CMF state shared by the series, the buffer list, and the stream hub.
/// </summary>
internal sealed class CmfState
{
    private readonly int _lookbackPeriods;
    private readonly Queue<(double Volume, double Mfv)> _window;

    internal CmfState(int lookbackPeriods)
    {
        _lookbackPeriods = lookbackPeriods;
        _window = new(lookbackPeriods);
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="bar">Next bar, in time order.</param>
    /// <returns>CMF result for the bar.</returns>
    internal CmfResult Increment(IBar bar)
    {
        (double mfm, double mfv) = Push(bar);

        double? cmf = null;

        if (_window.Count == _lookbackPeriods)
        {
            double sumMfv = 0;
            double sumVol = 0;

            foreach ((double v, double m) in _window)
            {
                sumVol += v;
                sumMfv += m;
            }

            double avgMfv = sumMfv / _lookbackPeriods;
            double avgVol = sumVol / _lookbackPeriods;

            if (avgVol != 0)
            {
                cmf = avgMfv / avgVol;
            }
        }

        return new CmfResult(
            Timestamp: bar.Timestamp,
            MoneyFlowMultiplier: mfm,
            MoneyFlowVolume: mfv,
            Cmf: cmf);
    }

    /// <summary>
    /// Adds a bar to the window without computing CMF.
    /// </summary>
    /// <param name="bar">Next bar, in time order.</param>
    /// <returns>Money flow multiplier and money flow volume of the bar.</returns>
    internal (double Mfm, double Mfv) Push(IBar bar)
    {
        double volume = (double)bar.Volume;
        double mfm = Adl.MoneyFlowMultiplier(
            (double)bar.High, (double)bar.Low, (double)bar.Close);
        double mfv = mfm * volume;

        _window.Update(_lookbackPeriods, (volume, mfv));
        return (mfm, mfv);
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset() => _window.Clear();
}
