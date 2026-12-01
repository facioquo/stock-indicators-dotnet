namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental pivot point state shared by the series, buffer list, and stream hub.
/// Each window's levels come from the prior window's open, high, low, and close.
/// </summary>
internal sealed class PivotPointsState
{
    private readonly BarInterval _windowSize;
    private readonly PivotPointType _pointType;

    private bool _isStarted;
    private int _windowId;
    private double _windowHigh;
    private double _windowLow;
    private double _windowOpen;
    private double _windowClose;
    private WindowPoint? _windowPoint;

    internal PivotPointsState(BarInterval windowSize, PivotPointType pointType)
    {
        _windowSize = windowSize;
        _pointType = pointType;
        Reset();
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="bar">Next bar, time sorted.</param>
    /// <returns>Levels from the prior window, or null during the first window.</returns>
    internal WindowPoint? Increment(IBar bar)
    {
        int windowEval = PivotPoints.GetWindowNumber(bar.Timestamp, _windowSize);

        if (!_isStarted)
        {
            _isStarted = true;
            _windowId = windowEval;
            _windowHigh = (double)bar.High;
            _windowLow = (double)bar.Low;
            _windowOpen = (double)bar.Open;
        }
        else if (windowEval != _windowId)
        {
            _windowId = windowEval;

            if (_pointType == PivotPointType.Woodie)
            {
                _windowOpen = (double)bar.Open;
            }

            _windowPoint = PivotPoints.GetPivotPoint(
                _pointType, _windowOpen, _windowHigh, _windowLow, _windowClose);

            _windowOpen = (double)bar.Open;
            _windowHigh = (double)bar.High;
            _windowLow = (double)bar.Low;
        }

        _windowHigh = (double)bar.High > _windowHigh ? (double)bar.High : _windowHigh;
        _windowLow = (double)bar.Low < _windowLow ? (double)bar.Low : _windowLow;
        _windowClose = (double)bar.Close;

        return _windowPoint;
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _isStarted = false;
        _windowPoint = null;
    }
}
