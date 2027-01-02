namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental ADX state shared by the series, the buffer list, and the stream hub.
/// </summary>
internal sealed class AdxState
{
    private readonly int _lookbackPeriods;

    // periods seen, held while the range is zero and capped once past the last warmup gate
    private int _periods;
    private bool _isFirstPeriod;
    private double _prevHigh;
    private double _prevLow;
    private double _prevClose;

    // Wilder-smoothed true range and directional movement, on the sum scale
    private double _prevTrs;
    private double _prevPdm;
    private double _prevMdm;
    private double _prevAdx;

    private double _sumTr;
    private double _sumPdm;
    private double _sumMdm;
    private double _sumDx;

    internal AdxState(int lookbackPeriods)
    {
        _lookbackPeriods = lookbackPeriods;
        Reset();
    }

    // mutable state, as the stream hub records it for rollback and state snapshots
    internal readonly record struct Snapshot(
        int Periods,
        bool IsFirstPeriod,
        double PrevHigh,
        double PrevLow,
        double PrevClose,
        double PrevTrs,
        double PrevPdm,
        double PrevMdm,
        double PrevAdx,
        double SumTr,
        double SumPdm,
        double SumMdm,
        double SumDx);

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>
    /// Directional indexes, DX, and ADX (NaN until it initializes),
    /// or null while the directional indexes are incalculable.
    /// </returns>
    internal (double Pdi, double Mdi, double Dx, double Adx)? Increment(
        double high, double low, double close)
    {
        // the period count gates each warmup, so a pruned stream cache does not stall it
        int i = _periods;
        if (_periods < 2 * _lookbackPeriods)
        {
            _periods++;
        }

        if (_isFirstPeriod)
        {
            _prevHigh = high;
            _prevLow = low;
            _prevClose = close;
            _isFirstPeriod = false;
            return null;
        }

        double hmph = high - _prevHigh;
        double plml = _prevLow - low;

        double tr = Tr.Increment(high, low, _prevClose);

        // the up move exceeds the down move when High + Low rises
        int direction = Numerical.ComparePriceSums(high + low, _prevHigh + _prevLow);
        double pdm1 = direction > 0 ? Math.Max(hmph, 0) : 0;
        double mdm1 = direction < 0 ? Math.Max(plml, 0) : 0;

        _prevHigh = high;
        _prevLow = low;
        _prevClose = close;

        if (i <= _lookbackPeriods)
        {
            _sumTr += tr;
            _sumPdm += pdm1;
            _sumMdm += mdm1;
        }

        if (i < _lookbackPeriods)
        {
            return null;
        }

        if (double.IsNaN(_prevTrs))
        {
            _prevTrs = _sumTr;
            _prevPdm = _sumPdm;
            _prevMdm = _sumMdm;
        }
        else
        {
            _prevTrs = _prevTrs - (_prevTrs / _lookbackPeriods) + tr;
            _prevPdm = _prevPdm - (_prevPdm / _lookbackPeriods) + pdm1;
            _prevMdm = _prevMdm - (_prevMdm / _lookbackPeriods) + mdm1;
        }

        if (_prevTrs == 0)
        {
            // hold the count, so the first ADX averages a full window of DX values
            _periods = _lookbackPeriods;
            return null;
        }

        double pdi = 100 * _prevPdm / _prevTrs;
        double mdi = 100 * _prevMdm / _prevTrs;

        double dx = pdi == mdi
            ? 0
            : pdi + mdi != 0
            ? 100 * Math.Abs(pdi - mdi) / (pdi + mdi)
            : double.NaN;

        double adx = double.NaN;

        if (i < 2 * _lookbackPeriods)
        {
            _sumDx += dx;

            if (double.IsNaN(_prevAdx) && i == (2 * _lookbackPeriods) - 1)
            {
                adx = _sumDx / _lookbackPeriods;
                _prevAdx = adx;
            }
        }
        else
        {
            adx = Smma.Increment(_lookbackPeriods, _prevAdx, dx);
            _prevAdx = adx;
        }

        return (pdi, mdi, dx, adx);
    }

    internal Snapshot Capture()
        => new(
            _periods,
            _isFirstPeriod,
            _prevHigh,
            _prevLow,
            _prevClose,
            _prevTrs,
            _prevPdm,
            _prevMdm,
            _prevAdx,
            _sumTr,
            _sumPdm,
            _sumMdm,
            _sumDx);

    internal void Restore(in Snapshot s)
    {
        _periods = s.Periods;
        _isFirstPeriod = s.IsFirstPeriod;
        _prevHigh = s.PrevHigh;
        _prevLow = s.PrevLow;
        _prevClose = s.PrevClose;
        _prevTrs = s.PrevTrs;
        _prevPdm = s.PrevPdm;
        _prevMdm = s.PrevMdm;
        _prevAdx = s.PrevAdx;
        _sumTr = s.SumTr;
        _sumPdm = s.SumPdm;
        _sumMdm = s.SumMdm;
        _sumDx = s.SumDx;
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
        => Restore(new Snapshot(
            Periods: 0,
            IsFirstPeriod: true,
            PrevHigh: 0,
            PrevLow: 0,
            PrevClose: 0,
            PrevTrs: double.NaN,
            PrevPdm: double.NaN,
            PrevMdm: double.NaN,
            PrevAdx: double.NaN,
            SumTr: 0,
            SumPdm: 0,
            SumMdm: 0,
            SumDx: 0));
}
