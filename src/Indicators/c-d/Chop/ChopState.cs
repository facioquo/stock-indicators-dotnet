namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental CHOP state shared by the series, the buffer list, and the stream hub.
/// </summary>
internal sealed class ChopState
{
    private readonly double _logLookback;

    // one ring of the lookback window, so a single pass finds the sum, highest, and lowest
    private readonly double[] _trueHigh;
    private readonly double[] _trueLow;
    private readonly double[] _trueRange;
    private int _head;  // next write position
    private int _fill;  // count of valid entries

    private bool _isInitialized;
    private double _prevClose;

    internal ChopState(int lookbackPeriods)
    {
        _logLookback = Math.Log(lookbackPeriods);
        _trueHigh = new double[lookbackPeriods];
        _trueLow = new double[lookbackPeriods];
        _trueRange = new double[lookbackPeriods];
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>CHOP, or null while the window is filling or has no range.</returns>
    internal double? Increment(double high, double low, double close)
    {
        if (!_isInitialized)
        {
            _isInitialized = true;
            _prevClose = close;
            return null;
        }

        double trueHigh = Math.Max(high, _prevClose);
        double trueLow = Math.Min(low, _prevClose);
        _prevClose = close;

        int length = _trueRange.Length;
        _trueHigh[_head] = trueHigh;
        _trueLow[_head] = trueLow;
        _trueRange[_head] = trueHigh - trueLow;

        if (++_head == length)
        {
            _head = 0;
        }

        if (_fill < length)
        {
            _fill++;
            if (_fill < length)
            {
                return null;
            }
        }

        // summed newest first, as a lookback loop does, so results round the same:
        // the slots below the head, then the wrapped tail
        double sum = 0;
        double maxHigh = double.NegativeInfinity;
        double minLow = double.PositiveInfinity;

        for (int i = _head - 1; i >= 0; i--)
        {
            sum += _trueRange[i];
            maxHigh = _trueHigh[i] > maxHigh ? _trueHigh[i] : maxHigh;
            minLow = _trueLow[i] < minLow ? _trueLow[i] : minLow;
        }

        for (int i = length - 1; i >= _head; i--)
        {
            sum += _trueRange[i];
            maxHigh = _trueHigh[i] > maxHigh ? _trueHigh[i] : maxHigh;
            minLow = _trueLow[i] < minLow ? _trueLow[i] : minLow;
        }

        // a NaN true high or low makes its true range NaN, so the sum carries any NaN in the window
        if (double.IsNaN(sum))
        {
            return double.NaN;
        }

        double range = maxHigh - minLow;

        return range != 0
            ? 100 * (Math.Log(sum / range) / _logLookback)
            : null;
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _head = 0;
        _fill = 0;
        _isInitialized = false;
    }
}
