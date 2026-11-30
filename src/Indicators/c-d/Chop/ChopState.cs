namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental CHOP state shared by the series, the buffer list, and the stream hub.
/// </summary>
internal sealed class ChopState
{
    private readonly int _lookbackPeriods;
    private readonly double _logLookback;

    private CircularDoubleBuffer _trueHigh;
    private CircularDoubleBuffer _trueLow;
    private CircularDoubleBuffer _trueRange;

    private bool _isInitialized;
    private double _prevClose;

    internal ChopState(int lookbackPeriods)
    {
        _lookbackPeriods = lookbackPeriods;
        _logLookback = Math.Log(lookbackPeriods);
        _trueHigh = new(lookbackPeriods);
        _trueLow = new(lookbackPeriods);
        _trueRange = new(lookbackPeriods);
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

        _trueHigh.Add(trueHigh);
        _trueLow.Add(trueLow);
        _trueRange.Add(trueHigh - trueLow);

        if (!_trueRange.IsFull)
        {
            return null;
        }

        double range = _trueHigh.GetMax() - _trueLow.GetMin();

        // summed newest first, as a lookback loop does, so results round the same
        return range != 0
            ? 100 * (Math.Log(_trueRange.SumNewestFirst() / range) / _logLookback)
            : null;
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _trueHigh.Clear();
        _trueLow.Clear();
        _trueRange.Clear();
        _isInitialized = false;
    }
}
