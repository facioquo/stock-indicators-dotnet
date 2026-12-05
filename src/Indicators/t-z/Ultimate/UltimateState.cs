namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Ultimate Oscillator state shared by the series, buffer list,
/// and stream hub.
/// </summary>
internal sealed class UltimateState
{
    private readonly int _shortPeriods;
    private readonly int _middlePeriods;
    private readonly int _longPeriods;

    // buying pressure and true range over the long window
    private readonly Queue<(double Bp, double Tr)> _window;

    private double _prevClose;
    private bool _hasPrev;

    internal UltimateState(int shortPeriods, int middlePeriods, int longPeriods)
    {
        _shortPeriods = shortPeriods;
        _middlePeriods = middlePeriods;
        _longPeriods = longPeriods;

        _window = new(longPeriods);
    }

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>Ultimate Oscillator, NaN while incalculable.</returns>
    internal double Increment(double high, double low, double close)
    {
        if (!_hasPrev)
        {
            _prevClose = close;
            _hasPrev = true;
            return double.NaN;
        }

        double bp = close - Math.Min(low, _prevClose);
        double tr = Math.Max(high, _prevClose) - Math.Min(low, _prevClose);

        _prevClose = close;
        _window.Update(_longPeriods, (bp, tr));

        if (_window.Count < _longPeriods)
        {
            return double.NaN;
        }

        double sumBp1 = 0;
        double sumBp2 = 0;
        double sumBp3 = 0;

        double sumTr1 = 0;
        double sumTr2 = 0;
        double sumTr3 = 0;

        int p = 0;
        foreach ((double Bp, double Tr) in _window)
        {
            if (p >= _longPeriods - _shortPeriods)
            {
                sumBp1 += Bp;
                sumTr1 += Tr;
            }

            if (p >= _longPeriods - _middlePeriods)
            {
                sumBp2 += Bp;
                sumTr2 += Tr;
            }

            sumBp3 += Bp;
            sumTr3 += Tr;
            p++;
        }

        double avg1 = sumTr1 == 0 ? double.NaN : sumBp1 / sumTr1;
        double avg2 = sumTr2 == 0 ? double.NaN : sumBp2 / sumTr2;
        double avg3 = sumTr3 == 0 ? double.NaN : sumBp3 / sumTr3;

        return 100d * ((4d * avg1) + (2d * avg2) + avg3) / 7d;
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
    {
        _window.Clear();
        _hasPrev = false;
    }
}
