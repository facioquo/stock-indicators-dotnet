namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Stochastic Momentum Index state shared by the series, buffer
/// list, and stream hub. Each smoothing re-initializes on its first input after
/// warmup or a NaN.
/// </summary>
internal sealed class SmiState
{
    private readonly int _lookbackPeriods;
    private readonly double _k1;
    private readonly double _k2;
    private readonly double _kS;

    private readonly RollingWindow<(double High, double Low)> _window;

    private double _lastSmEma1;
    private double _lastSmEma2;
    private double _lastHlEma1;
    private double _lastHlEma2;
    private double _lastSignal;

    internal SmiState(int lookbackPeriods, double k1, double k2, double kS)
    {
        _lookbackPeriods = lookbackPeriods;
        _k1 = k1;
        _k2 = k2;
        _kS = kS;

        _window = new(lookbackPeriods);

        Reset();
    }

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>SMI and signal, each NaN while incalculable.</returns>
    internal (double smi, double signal) Increment(double high, double low, double close)
    {
        _window.Add((high, low));

        if (_window.Count < _lookbackPeriods)
        {
            return (double.NaN, double.NaN);
        }

        double hH = double.MinValue;
        double lL = double.MaxValue;

        foreach ((double High, double Low) in _window)
        {
            if (High > hH)
            {
                hH = High;
            }

            if (Low < lL)
            {
                lL = Low;
            }
        }

        double sm = close - (0.5d * (hH + lL));
        double hl = hH - lL;

        if (double.IsNaN(_lastSmEma1))
        {
            _lastSmEma1 = sm;
            _lastSmEma2 = _lastSmEma1;
            _lastHlEma1 = hl;
            _lastHlEma2 = _lastHlEma1;
        }

        double smEma1 = _lastSmEma1 + (_k1 * (sm - _lastSmEma1));
        double hlEma1 = _lastHlEma1 + (_k1 * (hl - _lastHlEma1));

        double smEma2 = _lastSmEma2 + (_k2 * (smEma1 - _lastSmEma2));
        double hlEma2 = _lastHlEma2 + (_k2 * (hlEma1 - _lastHlEma2));

        double smi = 100 * (smEma2 / (0.5 * hlEma2));

        if (double.IsNaN(_lastSignal))
        {
            _lastSignal = smi;
        }

        double signal = _lastSignal + (_kS * (smi - _lastSignal));

        _lastSmEma1 = smEma1;
        _lastSmEma2 = smEma2;
        _lastHlEma1 = hlEma1;
        _lastHlEma2 = hlEma2;
        _lastSignal = signal;

        return (smi, signal);
    }

    /// <summary>
    /// Sets this state to a copy of <paramref name="other"/>, which has the same settings.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(SmiState other)
    {
        _window.CopyFrom(other._window);

        _lastSmEma1 = other._lastSmEma1;
        _lastSmEma2 = other._lastSmEma2;
        _lastHlEma1 = other._lastHlEma1;
        _lastHlEma2 = other._lastHlEma2;
        _lastSignal = other._lastSignal;
    }

    /// <summary>
    /// Writes this state for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    internal void Write(BinaryWriter writer)
    {
        writer.Write(_lastSmEma1);
        writer.Write(_lastSmEma2);
        writer.Write(_lastHlEma1);
        writer.Write(_lastHlEma2);
        writer.Write(_lastSignal);
        SnapshotCodec.WriteWindow(writer, _window, static (w, bar) => {
            w.Write(bar.High);
            w.Write(bar.Low);
        });
    }

    /// <summary>
    /// Reads a state written by <see cref="Write"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Sets this state to the one read.</returns>
    /// <exception cref="InvalidDataException">A window holds more values than this state keeps.</exception>
    internal Action Read(BinaryReader reader)
    {
        double lastSmEma1 = reader.ReadDouble();
        double lastSmEma2 = reader.ReadDouble();
        double lastHlEma1 = reader.ReadDouble();
        double lastHlEma2 = reader.ReadDouble();
        double lastSignal = reader.ReadDouble();
        (double High, double Low)[] window = SnapshotCodec.ReadWindow(reader, _lookbackPeriods, static r => (r.ReadDouble(), r.ReadDouble()));

        return () => {
            _lastSmEma1 = lastSmEma1;
            _lastSmEma2 = lastSmEma2;
            _lastHlEma1 = lastHlEma1;
            _lastHlEma2 = lastHlEma2;
            _lastSignal = lastSignal;
            SnapshotCodec.LoadWindow(_window, window);
        };
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
    {
        _window.Clear();
        _lastSmEma1 = double.NaN;
        _lastSmEma2 = double.NaN;
        _lastHlEma1 = double.NaN;
        _lastHlEma2 = double.NaN;
        _lastSignal = double.NaN;
    }
}
