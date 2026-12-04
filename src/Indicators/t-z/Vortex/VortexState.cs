namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Vortex state shared by the series, the buffer list, and the stream hub.
/// </summary>
internal sealed class VortexState
{
    private readonly int _lookbackPeriods;
    private readonly Queue<(double Tr, double Pvm, double Nvm)> _buffer;

    private bool _isInitialized;
    private double _prevHigh;
    private double _prevLow;
    private double _prevClose;

    internal VortexState(int lookbackPeriods)
    {
        _lookbackPeriods = lookbackPeriods;
        _buffer = new(lookbackPeriods);
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>Positive and negative vortex indicators, each NaN while incalculable.</returns>
    internal (double Pvi, double Nvi) Increment(double high, double low, double close)
    {
        if (!_isInitialized)
        {
            _isInitialized = true;
            _prevHigh = high;
            _prevLow = low;
            _prevClose = close;
            return (double.NaN, double.NaN);
        }

        _buffer.Update(_lookbackPeriods, (
            Tr.Increment(high, low, _prevClose),
            Math.Abs(high - _prevLow),
            Math.Abs(low - _prevHigh)));

        _prevHigh = high;
        _prevLow = low;
        _prevClose = close;

        if (_buffer.Count < _lookbackPeriods)
        {
            return (double.NaN, double.NaN);
        }

        double sumTr = 0;
        double sumPvm = 0;
        double sumNvm = 0;

        foreach ((double tr, double pvm, double nvm) in _buffer)
        {
            sumTr += tr;
            sumPvm += pvm;
            sumNvm += nvm;
        }

        return sumTr is not 0
            ? (sumPvm / sumTr, sumNvm / sumTr)
            : (double.NaN, double.NaN);
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _buffer.Clear();
        _isInitialized = false;
    }
}
