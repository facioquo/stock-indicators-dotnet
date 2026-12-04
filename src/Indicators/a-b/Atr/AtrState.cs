namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental ATR state shared by the series and the buffer list.
/// </summary>
internal sealed class AtrState
{
    private readonly int _lookbackPeriods;

    private double _prevClose;
    private double _prevAtr;
    private double _sumTr;

    internal AtrState(int lookbackPeriods)
    {
        _lookbackPeriods = lookbackPeriods;
        Reset();
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="i">Index of the bar, which gates the warmup as in the static series.</param>
    /// <param name="timestamp">Timestamp of the bar.</param>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>The ATR result.</returns>
    internal AtrResult Increment(int i, DateTime timestamp, double high, double low, double close)
    {
        if (i == 0)
        {
            _prevClose = close;
            return new AtrResult(timestamp);
        }

        double tr = Tr.Increment(high, low, _prevClose);
        _prevClose = close;

        double atr;
        double? atrp;

        if (i >= _lookbackPeriods)
        {
            if (double.IsNaN(_prevAtr))
            {
                _sumTr += tr;
                atr = _sumTr / _lookbackPeriods;
            }
            else
            {
                atr = ((_prevAtr * (_lookbackPeriods - 1)) + tr) / _lookbackPeriods;
            }

            atrp = close == 0 ? null : atr / close * 100;
            _prevAtr = atr;
        }
        else
        {
            _sumTr += tr;
            atr = double.NaN;
            atrp = null;
        }

        return new AtrResult(
            Timestamp: timestamp,
            Tr: tr.NaN2Null(),
            Atr: atr.NaN2Null(),
            Atrp: atrp);
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _prevClose = double.NaN;
        _prevAtr = double.NaN;
        _sumTr = 0;
    }
}
