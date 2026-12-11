namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental rolling pivot state shared by the series, buffer list, and stream hub.
/// The window holds the <c>windowPeriods</c> bars that end <c>offsetPeriods + 1</c> bars back.
/// </summary>
internal sealed class RollingPivotsState
{
    private readonly int _windowPeriods;
    private readonly int _offsetPeriods;
    private readonly PivotPointType _pointType;

    private readonly Queue<IBar> _offsetBuffer;
    private CircularDoubleBuffer _highWindow;
    private CircularDoubleBuffer _lowWindow;

    internal RollingPivotsState(int windowPeriods, int offsetPeriods, PivotPointType pointType)
    {
        _windowPeriods = windowPeriods;
        _offsetPeriods = offsetPeriods;
        _pointType = pointType;

        _offsetBuffer = new(offsetPeriods + 1);
        _highWindow = new(windowPeriods);
        _lowWindow = new(windowPeriods);
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="i">Index of the bar, which gates the warmup.</param>
    /// <param name="bar">Next bar, time sorted.</param>
    /// <returns>Levels for the bar, or null during warmup.</returns>
    internal WindowPoint? Increment(long i, IBar bar)
    {
        WindowPoint? wp = i < _windowPeriods + _offsetPeriods
            ? null
            : PivotPoints.GetPivotPoint(
                _pointType,
                (double)bar.Open,
                _highWindow.GetMax(),
                _lowWindow.GetMin(),
                (double)_offsetBuffer.Peek().Close);

        Advance(bar);
        return wp;
    }

    /// <summary>
    /// Adds a bar without computing levels; the bar leaving the offset lag joins the window.
    /// </summary>
    /// <param name="bar">Next bar, time sorted.</param>
    internal void Advance(IBar bar)
    {
        _offsetBuffer.Update(_offsetPeriods + 1, bar);

        if (_offsetBuffer.Count == _offsetPeriods + 1)
        {
            IBar lagged = _offsetBuffer.Peek();
            _highWindow.Add((double)lagged.High);
            _lowWindow.Add((double)lagged.Low);
        }
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _offsetBuffer.Clear();
        _highWindow.Clear();
        _lowWindow.Clear();
    }
}
