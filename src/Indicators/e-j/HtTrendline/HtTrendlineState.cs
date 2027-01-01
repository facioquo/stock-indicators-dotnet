using System.Runtime.InteropServices;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental HT Trendline state shared by the buffer list and the stream hub.
/// </summary>
internal sealed class HtTrendlineState
{
    private readonly List<Step> _steps = [];

    internal int Count => _steps.Count;

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="value">Price for the period.</param>
    /// <returns>
    /// Dominant cycle periods (0 while incalculable), trendline, and smooth price (NaN during warmup or at a NaN).
    /// </returns>
    internal (int dcPeriods, double trendline, double smoothPrice) Increment(double value)
    {
        int i = _steps.Count;
        int age = NextAge(i > 0 ? _steps[i - 1].Age : 0, value);
        _steps.Add(new Step { Age = age, Pr = value });

        if (age <= 6)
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

        // average price over the dominant cycle, trimmed to the values since the last NaN
        int dcPeriods = (int)(double.IsNaN(c.Sd) ? 0 : c.Sd + 0.5);
        double sumPr = 0;
        for (int d = i - dcPeriods + 1; d <= i; d++)
        {
            if (d > i - age)
            {
                sumPr += s[d].Pr;
            }
            else
            {
                dcPeriods--;
            }
        }

        c.It = dcPeriods > 0 ? sumPr / dcPeriods : c.Pr;

        double trendline = age >= 12
            ? ((4 * c.It) + (3 * s[i - 1].It) + (2 * s[i - 2].It) + s[i - 3].It) / 10d
            : c.Pr;

        return (dcPeriods, trendline, c.Sp);
    }

    /// <summary>
    /// Counts the values since the last NaN, through the current one.
    /// </summary>
    /// <param name="prevAge">Count for the prior period, or 0 without one.</param>
    /// <param name="value">Price for the period.</param>
    private static int NextAge(int prevAge, double value)
        => double.IsNaN(value) ? 0 : prevAge + 1;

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
        }
    }

    /// <summary>
    /// Writes the age of the oldest step, then the oldest steps, for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    /// <param name="count">Steps to write, from the oldest.</param>
    internal void WriteFirst(BinaryWriter writer, int count)
    {
        writer.Write(count > 0 ? _steps[0].Age : 0);
        SnapshotCodec.WriteWindow(writer, _steps.GetRange(0, count), static (w, step) => {
            w.Write(step.Pr);
            w.Write(step.Sp);
            w.Write(step.Dt);
            w.Write(step.Pd);
            w.Write(step.Q1);
            w.Write(step.I1);
            w.Write(step.Q2);
            w.Write(step.I2);
            w.Write(step.Re);
            w.Write(step.Im);
            w.Write(step.Sd);
            w.Write(step.It);
        });
    }

    /// <summary>
    /// Reads steps written by <see cref="WriteFirst"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <param name="capacity">Most steps the record may hold, all of which it holds once any were dropped.</param>
    /// <returns>Replaces every step with the ones read.</returns>
    /// <exception cref="InvalidDataException">
    /// The age is negative or doesn't match the oldest step, or the record holds more than
    /// <paramref name="capacity"/> steps, or fewer once any were dropped.
    /// </exception>
    internal Action ReadFirst(BinaryReader reader, int capacity)
    {
        int firstAge = SnapshotCodec.ReadCount(reader);
        Step[] steps = SnapshotCodec.ReadWindow(reader, capacity, static r => new Step {
            Pr = r.ReadDouble(),
            Sp = r.ReadDouble(),
            Dt = r.ReadDouble(),
            Pd = r.ReadDouble(),
            Q1 = r.ReadDouble(),
            I1 = r.ReadDouble(),
            Q2 = r.ReadDouble(),
            I2 = r.ReadDouble(),
            Re = r.ReadDouble(),
            Im = r.ReadDouble(),
            Sd = r.ReadDouble(),
            It = r.ReadDouble()
        });

        // steps are dropped only past the full window, so a shorter one starts at the first value
        bool isValid = steps.Length == 0
            ? firstAge == 0
            : double.IsNaN(steps[0].Pr) ? firstAge == 0
            : firstAge == 1 || (firstAge > 1 && steps.Length == capacity);

        if (!isValid)
        {
            throw new InvalidDataException(
                $"HTL oldest step has an age of {firstAge}, which its {steps.Length} kept steps don't allow.");
        }

        for (int i = 0; i < steps.Length; i++)
        {
            steps[i].Age = i == 0 ? firstAge : NextAge(steps[i - 1].Age, steps[i].Pr);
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

    private record struct Step
    {
        public int Age; // values since the last NaN, through this one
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
