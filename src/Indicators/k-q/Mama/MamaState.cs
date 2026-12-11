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
                sum += s[p].Pr;
            }

            c.Mama = c.Fama = sum / 6;
            return (c.Mama, c.Fama);
        }

        // steps from the last seed back read as zero, so the seed never rewrites history
        int age = s[i - 1].Age;
        ref readonly Step s1 = ref Prior(s, i, 1, age);
        ref readonly Step s2 = ref Prior(s, i, 2, age);
        ref readonly Step s3 = ref Prior(s, i, 3, age);
        ref readonly Step s4 = ref Prior(s, i, 4, age);
        ref readonly Step s6 = ref Prior(s, i, 6, age);
        c.Age = Math.Min(age + 1, 6);

        double adj = (0.075 * s1.Pd) + 0.54;

        // smooth and detrender
        c.Sm = ((4 * c.Pr) + (3 * s[i - 1].Pr) + (2 * s[i - 2].Pr) + s[i - 3].Pr) / 10;
        c.Dt = ((0.0962 * c.Sm) + (0.5769 * s2.Sm) - (0.5769 * s4.Sm) - (0.0962 * s6.Sm)) * adj;

        // in-phase and quadrature
        c.Q1 = ((0.0962 * c.Dt) + (0.5769 * s2.Dt) - (0.5769 * s4.Dt) - (0.0962 * s6.Dt)) * adj;
        c.I1 = s3.Dt;

        // advance the phases by 90 degrees
        double jI = ((0.0962 * c.I1) + (0.5769 * s2.I1) - (0.5769 * s4.I1) - (0.0962 * s6.I1)) * adj;
        double jQ = ((0.0962 * c.Q1) + (0.5769 * s2.Q1) - (0.5769 * s4.Q1) - (0.0962 * s6.Q1)) * adj;

        // phasor addition for 3-bar averaging, then smoothing
        c.I2 = c.I1 - jQ;
        c.Q2 = c.Q1 + jI;
        c.I2 = (0.2 * c.I2) + (0.8 * s1.I2);
        c.Q2 = (0.2 * c.Q2) + (0.8 * s1.Q2);

        // homodyne discriminator, then smoothing
        c.Re = (c.I2 * s1.I2) + (c.Q2 * s1.Q2);
        c.Im = (c.I2 * s1.Q2) - (c.Q2 * s1.I2);
        c.Re = (0.2 * c.Re) + (0.8 * s1.Re);
        c.Im = (0.2 * c.Im) + (0.8 * s1.Im);

        // period, bounded and smoothed
        double prevPd = s1.Pd;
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
        double delta = Math.Max(s1.Ph - c.Ph, 1);
        double alpha = Math.Max(_fastLimit / delta, _slowLimit);

        c.Mama = (alpha * c.Pr) + ((1d - alpha) * prevMama);
        c.Fama = (0.5 * alpha * c.Mama) + ((1d - (0.5 * alpha)) * prevFama);
        return (c.Mama, c.Fama);
    }

    /// <summary>
    /// Returns the step <paramref name="back"/> periods before <paramref name="i"/>,
    /// or an empty step when that is at or before the last seed.
    /// </summary>
    /// <param name="s">Steps so far.</param>
    /// <param name="i">Index of the current step.</param>
    /// <param name="back">Number of periods to look back.</param>
    /// <param name="age">Periods from the previous step back to the last seed.</param>
    /// <returns>The prior step, or an empty one.</returns>
    private static ref readonly Step Prior(ReadOnlySpan<Step> s, int i, int back, int age)
        => ref back > age ? ref Empty : ref s[i - back];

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
    /// Writes the oldest steps for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    /// <param name="count">Steps to write, from the oldest.</param>
    internal void WriteFirst(BinaryWriter writer, int count)
        => SnapshotCodec.WriteWindow(writer, _steps.GetRange(0, count), static (w, step) => {
            w.Write(step.Age);
            w.Write(step.Pr);
            w.Write(step.Sm);
            w.Write(step.Dt);
            w.Write(step.Pd);
            w.Write(step.Q1);
            w.Write(step.I1);
            w.Write(step.Q2);
            w.Write(step.I2);
            w.Write(step.Re);
            w.Write(step.Im);
            w.Write(step.Ph);
            w.Write(step.Mama);
            w.Write(step.Fama);
        });

    /// <summary>
    /// Reads steps written by <see cref="WriteFirst"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <param name="capacity">Most steps the record may hold.</param>
    /// <returns>Replaces every step with the ones read.</returns>
    /// <exception cref="InvalidDataException">The record holds more than <paramref name="capacity"/> steps, or an age out of range.</exception>
    internal Action ReadFirst(BinaryReader reader, int capacity)
    {
        Step[] steps = SnapshotCodec.ReadWindow(reader, capacity, static r => new Step {
            Age = r.ReadInt32(),
            Pr = r.ReadDouble(),
            Sm = r.ReadDouble(),
            Dt = r.ReadDouble(),
            Pd = r.ReadDouble(),
            Q1 = r.ReadDouble(),
            I1 = r.ReadDouble(),
            Q2 = r.ReadDouble(),
            I2 = r.ReadDouble(),
            Re = r.ReadDouble(),
            Im = r.ReadDouble(),
            Ph = r.ReadDouble(),
            Mama = r.ReadDouble(),
            Fama = r.ReadDouble()
        });

        if (steps.Any(static s => s.Age is < 0 or > 6))
        {
            throw new InvalidDataException("MAMA step age is out of range.");
        }

        return () => {
            _steps.Clear();
            _steps.AddRange(steps);
        };
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset() => _steps.Clear();

    private static readonly Step Empty;

    private record struct Step
    {
        public int Age; // periods since the last seed, capped at the deepest lookback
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
