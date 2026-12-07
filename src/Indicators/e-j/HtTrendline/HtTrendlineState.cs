using System.Runtime.InteropServices;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental HT Trendline state shared by the buffer list and the stream hub.
/// </summary>
internal sealed class HtTrendlineState
{
    private readonly List<Step> _steps = [];

    // steps dropped from the front, so positions count from the first value
    private int _offset;

    internal int Count => _steps.Count;

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="value">Price for the period.</param>
    /// <returns>
    /// Dominant cycle periods (0 while incalculable), trendline, and smooth price (NaN during warmup).
    /// </returns>
    internal (int dcPeriods, double trendline, double smoothPrice) Increment(double value)
    {
        int i = _steps.Count;
        _steps.Add(new Step { Pr = value });

        if (i + _offset <= 5)
        {
            return (0, value, double.NaN);
        }

        Span<Step> s = CollectionsMarshal.AsSpan(_steps);
        ref Step c = ref s[i];

        double adj = (0.075 * s[i - 1].Pd) + 0.54;

        // smooth and detrender
        c.Sp = ((4 * c.Pr) + (3 * s[i - 1].Pr) + (2 * s[i - 2].Pr) + s[i - 3].Pr) / 10;
        c.Dt = ((0.0962 * c.Sp) + (0.5769 * s[i - 2].Sp) - (0.5769 * s[i - 4].Sp) - (0.0962 * s[i - 6].Sp)) * adj;

        // in-phase and quadrature
        c.Q1 = ((0.0962 * c.Dt) + (0.5769 * s[i - 2].Dt) - (0.5769 * s[i - 4].Dt) - (0.0962 * s[i - 6].Dt)) * adj;
        c.I1 = s[i - 3].Dt;

        // advance the phases by 90 degrees
        double jI = ((0.0962 * c.I1) + (0.5769 * s[i - 2].I1) - (0.5769 * s[i - 4].I1) - (0.0962 * s[i - 6].I1)) * adj;
        double jQ = ((0.0962 * c.Q1) + (0.5769 * s[i - 2].Q1) - (0.5769 * s[i - 4].Q1) - (0.0962 * s[i - 6].Q1)) * adj;

        // phasor addition for 3-bar averaging, then smoothing
        c.I2 = c.I1 - jQ;
        c.Q2 = c.Q1 + jI;
        c.I2 = (0.2 * c.I2) + (0.8 * s[i - 1].I2);
        c.Q2 = (0.2 * c.Q2) + (0.8 * s[i - 1].Q2);

        // homodyne discriminator, then smoothing
        c.Re = (c.I2 * s[i - 1].I2) + (c.Q2 * s[i - 1].Q2);
        c.Im = (c.I2 * s[i - 1].Q2) - (c.Q2 * s[i - 1].I2);
        c.Re = (0.2 * c.Re) + (0.8 * s[i - 1].Re);
        c.Im = (0.2 * c.Im) + (0.8 * s[i - 1].Im);

        // period, bounded and smoothed
        double prevPd = s[i - 1].Pd;
        c.Pd = c.Im != 0 && c.Re != 0
            ? 2 * Math.PI / DeMath.Atan(c.Im / c.Re)
            : 0d;
        c.Pd = c.Pd > 1.5 * prevPd ? 1.5 * prevPd : c.Pd;
        c.Pd = c.Pd < 0.67 * prevPd ? 0.67 * prevPd : c.Pd;
        c.Pd = c.Pd < 6d ? 6d : c.Pd;
        c.Pd = c.Pd > 50d ? 50d : c.Pd;
        c.Pd = (0.2 * c.Pd) + (0.8 * prevPd);
        c.Sd = (0.33 * c.Pd) + (0.67 * s[i - 1].Sd);

        // average price over the dominant cycle, trimmed to the values seen
        int dcPeriods = (int)(double.IsNaN(c.Sd) ? 0 : c.Sd + 0.5);
        double sumPr = 0;
        for (int d = i - dcPeriods + 1; d <= i; d++)
        {
            if (d + _offset >= 0)
            {
                sumPr += s[d].Pr;
            }
            else
            {
                dcPeriods--;
            }
        }

        c.It = dcPeriods > 0 ? sumPr / dcPeriods : c.Pr;

        double trendline = i + _offset >= 11
            ? ((4 * c.It) + (3 * s[i - 1].It) + (2 * s[i - 2].It) + s[i - 3].It) / 10d
            : c.Pr;

        return (dcPeriods, trendline, c.Sp);
    }

    /// <summary>
    /// Drops all but the oldest <paramref name="count"/> steps.
    /// </summary>
    /// <param name="count">Number of steps to keep.</param>
    internal void KeepFirst(int count)
    {
        if (count < _steps.Count)
        {
            _steps.RemoveRange(count, _steps.Count - count);
        }
    }

    /// <summary>
    /// Drops all but the newest <paramref name="count"/> steps.
    /// </summary>
    /// <param name="count">Number of steps to keep.</param>
    internal void KeepLast(int count)
    {
        int removed = _steps.Count - count;
        if (removed > 0)
        {
            _steps.RemoveRange(0, removed);
            _offset += removed;
        }
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
    {
        _steps.Clear();
        _offset = 0;
    }

    private record struct Step
    {
        public double Pr; // price
        public double Sp; // smooth price
        public double Dt; // detrender
        public double Pd; // period
        public double Q1; // quadrature
        public double I1; // in-phase
        public double Q2; // adj. quadrature
        public double I2; // adj. in-phase
        public double Re; // real part
        public double Im; // imaginary part
        public double Sd; // smooth period
        public double It; // instantaneous trend (raw)
    }
}
