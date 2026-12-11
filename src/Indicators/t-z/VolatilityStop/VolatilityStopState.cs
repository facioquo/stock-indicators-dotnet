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
        bool isLong = _isLong;

        if (!Advance(close, prevAtr, out double? sar, out bool isStop))
        {
            return new VolatilityStopResult(timestamp);
        }

        return new VolatilityStopResult(
            Timestamp: timestamp,
            Sar: sar,
            IsStop: isStop,
            UpperBand: isLong ? null : sar,
            LowerBand: isLong ? sar : null);
    }

    /// <summary>
    /// Advances the state by one period without building a result.
    /// </summary>
    /// <param name="close">Close price of the period.</param>
    /// <param name="prevAtr">ATR of the prior period, or NaN.</param>
    /// <param name="sar">Stop and reverse level of the period, or null.</param>
    /// <param name="isStop">Whether the close crossed the stop and reversed the trend.</param>
    /// <returns><see langword="false"/> while the warmup periods fill.</returns>
    internal bool Advance(double close, double prevAtr, out double? sar, out bool isStop)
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

            sar = null;
            isStop = false;
            return false;
        }

        // stop and reverse threshold
        double arc = prevAtr * _multiplier;
        sar = (_isLong ? _sic - arc : _sic + arc).NaN2Null();
        isStop = (_isLong && close < sar) || (!_isLong && close > sar);

        if (isStop)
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

        return true;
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
    /// Writes this state for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    internal void Write(BinaryWriter writer)
    {
        writer.Write(_sic);
        writer.Write(_isLong);
        writer.Write(FirstStopFound);
        SnapshotCodec.WriteWindow(writer, _warmupCloses);
    }

    /// <summary>
    /// Reads a state written by <see cref="Write"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Sets this state to the one read.</returns>
    /// <exception cref="InvalidDataException">A window holds more values than this state keeps.</exception>
    internal Action Read(BinaryReader reader)
    {
        double sic = reader.ReadDouble();
        bool isLong = SnapshotCodec.ReadFlag(reader);
        bool firstStopFound = SnapshotCodec.ReadFlag(reader);
        double[] warmupCloses = SnapshotCodec.ReadWindow(reader, _lookbackPeriods);

        return () => {
            _sic = sic;
            _isLong = isLong;
            FirstStopFound = firstStopFound;
            _warmupCloses.Clear();
            _warmupCloses.AddRange(warmupCloses);
        };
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
