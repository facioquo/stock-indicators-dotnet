namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Volatility Stop state shared by the series, the buffer list, and the stream hub.
/// </summary>
internal sealed class VolatilityStopState
{
    private readonly int _lookbackPeriods;
    private readonly double _multiplier;

    // closes of the warmup periods, which seed the trend guess
    private readonly List<double> _warmupCloses;

    // significant close
    private double _sic;
    private bool _isLong;

    internal VolatilityStopState(int lookbackPeriods, double multiplier)
    {
        _lookbackPeriods = lookbackPeriods;
        _multiplier = multiplier;
        _warmupCloses = [with(lookbackPeriods)];
    }

    /// <summary>
    /// Gets a value indicating whether a stop has occurred; results through the first one are a guess.
    /// </summary>
    internal bool FirstStopFound { get; private set; }

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="timestamp">Timestamp of the period.</param>
    /// <param name="close">Close price of the period.</param>
    /// <param name="prevAtr">ATR of the prior period, or NaN.</param>
    /// <returns>The Volatility Stop result.</returns>
    internal VolatilityStopResult Increment(DateTime timestamp, double close, double prevAtr)
    {
        if (_warmupCloses.Count < _lookbackPeriods)
        {
            _warmupCloses.Add(close);

            if (_warmupCloses.Count == _lookbackPeriods)
            {
                _sic = _warmupCloses[0];
                _isLong = close > _sic;

                foreach (double c in _warmupCloses)
                {
                    _sic = _isLong ? Math.Max(_sic, c) : Math.Min(_sic, c);
                }
            }

            return new VolatilityStopResult(timestamp);
        }

        // stop and reverse threshold
        double arc = prevAtr * _multiplier;
        double? sar = (_isLong ? _sic - arc : _sic + arc).NaN2Null();

        VolatilityStopResult r = new(
            Timestamp: timestamp,
            Sar: sar,
            IsStop: (_isLong && close < sar) || (!_isLong && close > sar),
            UpperBand: _isLong ? null : sar,
            LowerBand: _isLong ? sar : null);

        if (r.IsStop == true)
        {
            FirstStopFound = true;
            _sic = close;
            _isLong = !_isLong;
        }
        else
        {
            // extreme favorable close while in trade
            _sic = _isLong ? Math.Max(_sic, close) : Math.Min(_sic, close);
        }

        return r;
    }

    /// <summary>
    /// Sets this state to a copy of <paramref name="other"/>, which has the same periods.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(VolatilityStopState other)
    {
        _warmupCloses.Clear();
        _warmupCloses.AddRange(other._warmupCloses);
        _sic = other._sic;
        _isLong = other._isLong;
        FirstStopFound = other.FirstStopFound;
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
    {
        _warmupCloses.Clear();
        _sic = 0;
        _isLong = false;
        FirstStopFound = false;
    }
}
