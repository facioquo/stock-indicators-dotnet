namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental PVO state shared by the buffer list and the stream hub. Each EMA
/// and the signal re-initialize as an SMA after warmup or a NaN gap, as in the
/// static series.
/// </summary>
internal sealed class PvoState
{
    private readonly int _fastPeriods;
    private readonly int _slowPeriods;
    private readonly int _signalPeriods;

    private readonly double _fastK;
    private readonly double _slowK;
    private readonly double _signalK;

    // windows each seed averages: volumes, and the PVO values before the current one
    private readonly Queue<double> _fastValues;
    private readonly Queue<double> _slowValues;
    private readonly Queue<double> _priorPvos;

    private double _fastEma;
    private double _slowEma;
    private double _signal;

    internal PvoState(int fastPeriods, int slowPeriods, int signalPeriods)
    {
        _fastPeriods = fastPeriods;
        _slowPeriods = slowPeriods;
        _signalPeriods = signalPeriods;

        _fastK = 2d / (fastPeriods + 1);
        _slowK = 2d / (slowPeriods + 1);
        _signalK = 2d / (signalPeriods + 1);

        _fastValues = new(fastPeriods);
        _slowValues = new(slowPeriods);
        _priorPvos = new(Math.Max(1, signalPeriods - 1));

        Reset();
    }

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="value">Volume for the period.</param>
    /// <returns>PVO and signal, each NaN while incalculable.</returns>
    internal (double pvo, double signal) Increment(double value)
    {
        _fastValues.Update(_fastPeriods, value);
        _slowValues.Update(_slowPeriods, value);

        // an incomplete window averages to NaN, as the EMA of a NaN seed would
        _fastEma = double.IsNaN(_fastEma)
            ? _fastValues.Average(_fastPeriods)
            : Ema.Increment(_fastK, _fastEma, value);

        _slowEma = double.IsNaN(_slowEma)
            ? _slowValues.Average(_slowPeriods)
            : Ema.Increment(_slowK, _slowEma, value);

        double pvo = _slowEma != 0
            ? 100 * ((_fastEma - _slowEma) / _slowEma)
            : double.NaN;

        if (double.IsNaN(_signal) && _priorPvos.Count == _signalPeriods - 1)
        {
            // current PVO first, then prior values, in the static series order
            double sum = pvo;
            foreach (double prior in _priorPvos)
            {
                sum += prior;
            }

            _signal = sum / _signalPeriods;
        }
        else
        {
            _signal = Ema.Increment(_signalK, _signal, pvo);
        }

        if (_signalPeriods > 1)
        {
            _priorPvos.Update(_signalPeriods - 1, pvo);
        }

        return (pvo, _signal);
    }

    /// <summary>
    /// Sets this state to a copy of <paramref name="other"/>, which has the same periods.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(PvoState other)
    {
        _fastValues.CopyFrom(other._fastValues);
        _slowValues.CopyFrom(other._slowValues);
        _priorPvos.CopyFrom(other._priorPvos);

        _fastEma = other._fastEma;
        _slowEma = other._slowEma;
        _signal = other._signal;
    }

    /// <summary>
    /// Writes this state for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    internal void Write(BinaryWriter writer)
    {
        writer.Write(_fastEma);
        writer.Write(_slowEma);
        writer.Write(_signal);
        SnapshotCodec.WriteWindow(writer, _fastValues);
        SnapshotCodec.WriteWindow(writer, _slowValues);
        SnapshotCodec.WriteWindow(writer, _priorPvos);
    }

    /// <summary>
    /// Reads a state written by <see cref="Write"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Sets this state to the one read.</returns>
    /// <exception cref="InvalidDataException">A window holds more values than this state keeps.</exception>
    internal Action Read(BinaryReader reader)
    {
        double fastEma = reader.ReadDouble();
        double slowEma = reader.ReadDouble();
        double signal = reader.ReadDouble();
        double[] fastValues = SnapshotCodec.ReadWindow(reader, _fastPeriods);
        double[] slowValues = SnapshotCodec.ReadWindow(reader, _slowPeriods);
        double[] priorPvos = SnapshotCodec.ReadWindow(reader, Math.Max(1, _signalPeriods - 1));

        return () => {
            _fastEma = fastEma;
            _slowEma = slowEma;
            _signal = signal;
            SnapshotCodec.LoadWindow(_fastValues, fastValues);
            SnapshotCodec.LoadWindow(_slowValues, slowValues);
            SnapshotCodec.LoadWindow(_priorPvos, priorPvos);
        };
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
    {
        _fastValues.Clear();
        _slowValues.Clear();
        _priorPvos.Clear();

        _fastEma = double.NaN;
        _slowEma = double.NaN;
        _signal = double.NaN;
    }
}
