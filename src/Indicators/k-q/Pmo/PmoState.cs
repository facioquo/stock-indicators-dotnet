namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental PMO state shared by the buffer list and the stream hub. Each
/// smoothing re-initializes as an SMA after warmup or a NaN gap, as in the
/// static series, and is an EMA otherwise.
/// </summary>
internal sealed class PmoState
{
    private readonly int _timePeriods;
    private readonly int _smoothPeriods;
    private readonly int _signalPeriods;

    private readonly double _smoothingConstant1;
    private readonly double _smoothingConstant2;
    private readonly double _smoothingConstant3;

    // windows each seed averages: ROC, scaled ROC EMA, and PMO
    private readonly Queue<double> _rocs;
    private readonly Queue<double> _rocEmas;
    private readonly Queue<double> _pmos;

    private double _prevPrice;
    private double _prevRocEma;
    private double _prevPmo;
    private double _prevSignal;

    internal PmoState(int timePeriods, int smoothPeriods, int signalPeriods)
    {
        _timePeriods = timePeriods;
        _smoothPeriods = smoothPeriods;
        _signalPeriods = signalPeriods;

        _smoothingConstant1 = 2d / smoothPeriods;
        _smoothingConstant2 = 2d / timePeriods;
        _smoothingConstant3 = 2d / (signalPeriods + 1);

        _rocs = new(timePeriods);
        _rocEmas = new(smoothPeriods);
        _pmos = new(signalPeriods);

        Reset();
    }

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="value">Value for the period.</param>
    /// <returns>PMO and signal, each NaN while incalculable.</returns>
    internal (double pmo, double signal) Increment(double value)
    {
        double roc = _prevPrice == 0 ? double.NaN : 100 * ((value / _prevPrice) - 1);
        _prevPrice = value;
        _rocs.Update(_timePeriods, roc);

        // an incomplete window averages to NaN, as the EMA of a NaN seed would
        double rocEma = double.IsNaN(_prevRocEma)
            ? _rocs.Average(_timePeriods)
            : _prevRocEma + (_smoothingConstant2 * (roc - _prevRocEma));

        double rocEmaScaled = rocEma * 10;
        _prevRocEma = rocEma;
        _rocEmas.Update(_smoothPeriods, rocEmaScaled);

        double pmo = double.IsNaN(_prevPmo)
            ? _rocEmas.Average(_smoothPeriods)
            : _prevPmo + (_smoothingConstant1 * (rocEmaScaled - _prevPmo));

        _prevPmo = pmo;
        _pmos.Update(_signalPeriods, pmo);

        _prevSignal = double.IsNaN(_prevSignal)
            ? _pmos.Average(_signalPeriods)
            : Ema.Increment(_smoothingConstant3, _prevSignal, pmo);

        return (pmo, _prevSignal);
    }

    /// <summary>
    /// Sets this state to a copy of <paramref name="other"/>, which has the same periods.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(PmoState other)
    {
        _rocs.CopyFrom(other._rocs);
        _rocEmas.CopyFrom(other._rocEmas);
        _pmos.CopyFrom(other._pmos);

        _prevPrice = other._prevPrice;
        _prevRocEma = other._prevRocEma;
        _prevPmo = other._prevPmo;
        _prevSignal = other._prevSignal;
    }

    /// <summary>
    /// Writes this state for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    internal void Write(BinaryWriter writer)
    {
        writer.Write(_prevPrice);
        writer.Write(_prevRocEma);
        writer.Write(_prevPmo);
        writer.Write(_prevSignal);
        SnapshotCodec.WriteWindow(writer, _rocs);
        SnapshotCodec.WriteWindow(writer, _rocEmas);
        SnapshotCodec.WriteWindow(writer, _pmos);
    }

    /// <summary>
    /// Reads a state written by <see cref="Write"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Sets this state to the one read.</returns>
    /// <exception cref="InvalidDataException">A window holds more values than this state keeps.</exception>
    internal Action Read(BinaryReader reader)
    {
        double prevPrice = reader.ReadDouble();
        double prevRocEma = reader.ReadDouble();
        double prevPmo = reader.ReadDouble();
        double prevSignal = reader.ReadDouble();
        double[] rocs = SnapshotCodec.ReadWindow(reader, _timePeriods);
        double[] rocEmas = SnapshotCodec.ReadWindow(reader, _smoothPeriods);
        double[] pmos = SnapshotCodec.ReadWindow(reader, _signalPeriods);

        return () => {
            _prevPrice = prevPrice;
            _prevRocEma = prevRocEma;
            _prevPmo = prevPmo;
            _prevSignal = prevSignal;
            SnapshotCodec.LoadWindow(_rocs, rocs);
            SnapshotCodec.LoadWindow(_rocEmas, rocEmas);
            SnapshotCodec.LoadWindow(_pmos, pmos);
        };
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
    {
        _rocs.Clear();
        _rocEmas.Clear();
        _pmos.Clear();

        _prevPrice = double.NaN;
        _prevRocEma = double.NaN;
        _prevPmo = double.NaN;
        _prevSignal = double.NaN;
    }
}
