using System.Runtime.InteropServices;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental MAMA state shared by the buffer list and the stream hub. It keeps
/// one step per value so a hub can roll back by truncating its history.
/// </summary>
internal sealed class MamaState
{
    private readonly double _fastLimit;
    private readonly double _slowLimit;
    private readonly List<Step> _steps = [];

    internal MamaState(double fastLimit, double slowLimit)
    {
        _fastLimit = fastLimit;
        _slowLimit = slowLimit;
    }

    internal int Count => _steps.Count;

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="value">Price for the period.</param>
    /// <returns>MAMA and FAMA, each NaN while incalculable.</returns>
    internal (double mama, double fama) Increment(double value)
    {
        int i = _steps.Count;
        _steps.Add(new Step { Pr = value, Mama = double.NaN, Fama = double.NaN });

        if (i < 5)
        {
            return (double.NaN, double.NaN);
        }

        Span<Step> s = CollectionsMarshal.AsSpan(_steps);
        ref Step c = ref s[i];
        double prevMama = s[i - 1].Mama;
        double prevFama = s[i - 1].Fama;

        // (re)initialize after warmup or a NaN gap
        if (double.IsNaN(prevMama))
        {
            double sum = 0;
            for (int p = i - 5; p <= i; p++)
            {
                s[p] = new Step { Pr = s[p].Pr, Mama = s[p].Mama, Fama = s[p].Fama };
                sum += s[p].Pr;
            }

            c.Mama = c.Fama = sum / 6;
            return (c.Mama, c.Fama);
        }

        double adj = (0.075 * s[i - 1].Pd) + 0.54;

        // smooth and detrender
        c.Sm = ((4 * c.Pr) + (3 * s[i - 1].Pr) + (2 * s[i - 2].Pr) + s[i - 3].Pr) / 10;
        c.Dt = ((0.0962 * c.Sm) + (0.5769 * s[i - 2].Sm) - (0.5769 * s[i - 4].Sm) - (0.0962 * s[i - 6].Sm)) * adj;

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
        c.Pd = c.Pd < 6 ? 6 : c.Pd;
        c.Pd = c.Pd > 50 ? 50 : c.Pd;
        c.Pd = (0.2 * c.Pd) + (0.8 * prevPd);

        // phase, its change, and the adaptive alpha
        c.Ph = c.I1 != 0 ? DeMath.Atan(c.Q1 / c.I1) * 180d / Math.PI : 0d;
        double delta = Math.Max(s[i - 1].Ph - c.Ph, 1);
        double alpha = Math.Max(_fastLimit / delta, _slowLimit);

        c.Mama = (alpha * c.Pr) + ((1d - alpha) * prevMama);
        c.Fama = (0.5 * alpha * c.Mama) + ((1d - (0.5 * alpha)) * prevFama);
        return (c.Mama, c.Fama);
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
        if (count < _steps.Count)
        {
            _steps.RemoveRange(0, _steps.Count - count);
        }
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset() => _steps.Clear();

    private record struct Step
    {
        public double Pr; // price
        public double Sm; // smooth
        public double Dt; // detrender
        public double Pd; // period
        public double Q1; // quadrature
        public double I1; // in-phase
        public double Q2; // adj. quadrature
        public double I2; // adj. in-phase
        public double Re; // real part
        public double Im; // imaginary part
        public double Ph; // phase
        public double Mama;
        public double Fama;
    }
}
