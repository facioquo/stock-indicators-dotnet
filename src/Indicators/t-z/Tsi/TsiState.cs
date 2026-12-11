namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental TSI state shared by the buffer list and the stream hub. Each
/// smoothing and the signal re-initialize as an SMA after warmup or a NaN gap,
/// as in the static series, and are an EMA otherwise.
/// </summary>
internal sealed class TsiState
{
    private readonly int _lookbackPeriods;
    private readonly int _smoothPeriods;
    private readonly int _signalPeriods;

    private readonly double _mult1;
    private readonly double _mult2;
    private readonly double _multS;

    // windows each seed averages: price changes, first smoothing, and prior TSI values
    private readonly Queue<double> _changes;
    private readonly Queue<double> _absChanges;
    private readonly Queue<double> _cs1s;
    private readonly Queue<double> _as1s;
    private readonly Queue<double> _priorTsis;

    private double _prevValue;
    private double _cs1;
    private double _as1;
    private double _cs2;
    private double _as2;
    private double _signal;

    internal TsiState(int lookbackPeriods, int smoothPeriods, int signalPeriods)
    {
        _lookbackPeriods = lookbackPeriods;
        _smoothPeriods = smoothPeriods;
        _signalPeriods = signalPeriods;

        _mult1 = 2d / (lookbackPeriods + 1);
        _mult2 = 2d / (smoothPeriods + 1);
        _multS = 2d / (signalPeriods + 1);

        _changes = new(lookbackPeriods);
        _absChanges = new(lookbackPeriods);
        _cs1s = new(smoothPeriods);
        _as1s = new(smoothPeriods);
        _priorTsis = new(Math.Max(1, signalPeriods - 1));

        Reset();
    }

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="i">Index of the period, which gates each warmup as in the static series.</param>
    /// <param name="value">Value for the period.</param>
    /// <returns>TSI and signal, each NaN while incalculable.</returns>
    internal (double tsi, double signal) Increment(long i, double value)
    {
        // price change, NaN for the first period or when either value is NaN
        double change = value - _prevValue;
        double absChange = Math.Abs(change);
        _prevValue = value;

        _changes.Update(_lookbackPeriods, change);
        _absChanges.Update(_lookbackPeriods, absChange);

        if (double.IsNaN(_cs1) && i >= _lookbackPeriods)
        {
            _cs1 = _changes.Average(_lookbackPeriods);
            _as1 = _absChanges.Average(_lookbackPeriods);
        }
        else
        {
            _cs1 = ((change - _cs1) * _mult1) + _cs1;
            _as1 = ((absChange - _as1) * _mult1) + _as1;
        }

        _cs1s.Update(_smoothPeriods, _cs1);
        _as1s.Update(_smoothPeriods, _as1);

        if (double.IsNaN(_cs2) && i >= _smoothPeriods)
        {
            _cs2 = _cs1s.Average(_smoothPeriods);
            _as2 = _as1s.Average(_smoothPeriods);
        }
        else
        {
            _cs2 = ((_cs1 - _cs2) * _mult2) + _cs2;
            _as2 = ((_as1 - _as2) * _mult2) + _as2;
        }

        double tsi = _as2 != 0
            ? 100d * (_cs2 / _as2)
            : double.NaN;

        if (_signalPeriods <= 1)
        {
            _signal = _signalPeriods == 1 ? tsi : double.NaN;
        }
        else
        {
            if (double.IsNaN(_signal) && i > _signalPeriods)
            {
                // current TSI first, then prior values, in the static series order
                double sum = tsi;
                foreach (double prior in _priorTsis)
                {
                    sum += prior;
                }

                _signal = sum / _signalPeriods;
            }
            else
            {
                _signal = ((tsi - _signal) * _multS) + _signal;
            }

            _priorTsis.Update(_signalPeriods - 1, tsi);
        }

        return (tsi, _signal);
    }

    /// <summary>
    /// Sets this state to a copy of <paramref name="other"/>, which has the same settings.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(TsiState other)
    {
        _changes.CopyFrom(other._changes);
        _absChanges.CopyFrom(other._absChanges);
        _cs1s.CopyFrom(other._cs1s);
        _as1s.CopyFrom(other._as1s);
        _priorTsis.CopyFrom(other._priorTsis);

        _prevValue = other._prevValue;
        _cs1 = other._cs1;
        _as1 = other._as1;
        _cs2 = other._cs2;
        _as2 = other._as2;
        _signal = other._signal;
    }

    /// <summary>
    /// Writes this state for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    internal void Write(BinaryWriter writer)
    {
        writer.Write(_prevValue);
        writer.Write(_cs1);
        writer.Write(_as1);
        writer.Write(_cs2);
        writer.Write(_as2);
        writer.Write(_signal);
        SnapshotCodec.WriteWindow(writer, _changes);
        SnapshotCodec.WriteWindow(writer, _absChanges);
        SnapshotCodec.WriteWindow(writer, _cs1s);
        SnapshotCodec.WriteWindow(writer, _as1s);
        SnapshotCodec.WriteWindow(writer, _priorTsis);
    }

    /// <summary>
    /// Reads a state written by <see cref="Write"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Sets this state to the one read.</returns>
    /// <exception cref="InvalidDataException">A window holds more values than this state keeps.</exception>
    internal Action Read(BinaryReader reader)
    {
        double prevValue = reader.ReadDouble();
        double cs1 = reader.ReadDouble();
        double as1 = reader.ReadDouble();
        double cs2 = reader.ReadDouble();
        double as2 = reader.ReadDouble();
        double signal = reader.ReadDouble();
        double[] changes = SnapshotCodec.ReadWindow(reader, _lookbackPeriods);
        double[] absChanges = SnapshotCodec.ReadWindow(reader, _lookbackPeriods);
        double[] cs1s = SnapshotCodec.ReadWindow(reader, _smoothPeriods);
        double[] as1s = SnapshotCodec.ReadWindow(reader, _smoothPeriods);
        double[] priorTsis = SnapshotCodec.ReadWindow(reader, Math.Max(1, _signalPeriods - 1));

        return () => {
            _prevValue = prevValue;
            _cs1 = cs1;
            _as1 = as1;
            _cs2 = cs2;
            _as2 = as2;
            _signal = signal;
            SnapshotCodec.LoadWindow(_changes, changes);
            SnapshotCodec.LoadWindow(_absChanges, absChanges);
            SnapshotCodec.LoadWindow(_cs1s, cs1s);
            SnapshotCodec.LoadWindow(_as1s, as1s);
            SnapshotCodec.LoadWindow(_priorTsis, priorTsis);
        };
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
    {
        _changes.Clear();
        _absChanges.Clear();
        _cs1s.Clear();
        _as1s.Clear();
        _priorTsis.Clear();

        _prevValue = double.NaN;
        _cs1 = double.NaN;
        _as1 = double.NaN;
        _cs2 = double.NaN;
        _as2 = double.NaN;
        _signal = double.NaN;
    }
}
