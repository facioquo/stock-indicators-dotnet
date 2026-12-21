namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Williams Alligator from incremental reusable values.
/// </summary>
public class AlligatorList : BufferList<AlligatorResult>, IIncrementFromChain, IAlligator
{
    // the most recent values, enough for the longest periods + offset
    private readonly List<double> _values;
    private readonly int _capacity;

    private double _jaw;
    private double _teeth;
    private double _lips;

    /// <summary>
    /// Initializes a new instance of the <see cref="AlligatorList"/> class.
    /// </summary>
    /// <param name="jawPeriods">Lookback periods for the Jaw line.</param>
    /// <param name="jawOffset">Offset periods for the Jaw line.</param>
    /// <param name="teethPeriods">Lookback periods for the Teeth line.</param>
    /// <param name="teethOffset">Offset periods for the Teeth line.</param>
    /// <param name="lipsPeriods">Lookback periods for the Lips line.</param>
    /// <param name="lipsOffset">Offset periods for the Lips line.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lipsOffset"/> is invalid.</exception>
    public AlligatorList(
        int jawPeriods = 13,
        int jawOffset = 8,
        int teethPeriods = 8,
        int teethOffset = 5,
        int lipsPeriods = 5,
        int lipsOffset = 3)
    {
        Alligator.Validate(jawPeriods, jawOffset, teethPeriods, teethOffset, lipsPeriods, lipsOffset);

        JawPeriods = jawPeriods;
        JawOffset = jawOffset;
        TeethPeriods = teethPeriods;
        TeethOffset = teethOffset;
        LipsPeriods = lipsPeriods;
        LipsOffset = lipsOffset;

        _capacity = Math.Max(
            jawPeriods + jawOffset,
            Math.Max(teethPeriods + teethOffset, lipsPeriods + lipsOffset));

        _values = [with(_capacity)];

        Reset();

        Name = $"ALLIGATOR({jawPeriods}, {jawOffset}, {teethPeriods}, {teethOffset}, {lipsPeriods}, {lipsOffset})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AlligatorList"/> class with initial reusable values.
    /// </summary>
    /// <param name="jawPeriods">Lookback periods for the Jaw line.</param>
    /// <param name="jawOffset">Offset periods for the Jaw line.</param>
    /// <param name="teethPeriods">Lookback periods for the Teeth line.</param>
    /// <param name="teethOffset">Offset periods for the Teeth line.</param>
    /// <param name="lipsPeriods">Lookback periods for the Lips line.</param>
    /// <param name="lipsOffset">Offset periods for the Lips line.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public AlligatorList(
        int jawPeriods,
        int jawOffset,
        int teethPeriods,
        int teethOffset,
        int lipsPeriods,
        int lipsOffset,
        IReadOnlyList<IReusable> values)
        : this(jawPeriods, jawOffset, teethPeriods, teethOffset, lipsPeriods, lipsOffset) => Add(values);

    /// <inheritdoc/>
    public int JawPeriods { get; }

    /// <inheritdoc/>
    public int JawOffset { get; }

    /// <inheritdoc/>
    public int TeethPeriods { get; }

    /// <inheritdoc/>
    public int TeethOffset { get; }

    /// <inheritdoc/>
    public int LipsPeriods { get; }

    /// <inheritdoc/>
    public int LipsOffset { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        if (_values.Count == _capacity)
        {
            _values.RemoveAt(0);
        }

        _values.Add(value);

        int i = TotalCount;

        AddInternal(new AlligatorResult(
            timestamp,
            Line(i, JawPeriods, JawOffset, ref _jaw).NaN2Null(),
            Line(i, TeethPeriods, TeethOffset, ref _teeth).NaN2Null(),
            Line(i, LipsPeriods, LipsOffset, ref _lips).NaN2Null()));
    }

    /// <summary>
    /// Advances one line: an SMMA of the value <paramref name="offset"/> periods back,
    /// seeded as an SMA at the start or after a NaN gap.
    /// </summary>
    /// <param name="i">Index of the current period.</param>
    /// <param name="periods">Smoothing periods for the line.</param>
    /// <param name="offset">Offset periods for the line.</param>
    /// <param name="prior">Prior line value, updated in place.</param>
    /// <returns>The line value, or NaN while incalculable.</returns>
    private double Line(int i, int periods, int offset, ref double prior)
    {
        if (i < periods + offset - 1)
        {
            return double.NaN;
        }

        if (double.IsNaN(prior))
        {
            double sum = 0;
            for (int p = periods + offset; p > offset; p--)
            {
                sum += _values[^p];
            }

            prior = sum / periods;
        }
        else
        {
            prior = ((prior * (periods - 1)) + _values[^(offset + 1)]) / periods;
        }

        return prior;
    }

    /// <inheritdoc />
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Add(value.Timestamp, value.Hl2OrValue());
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IReusable> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        for (int i = 0; i < values.Count; i++)
        {
            Add(values[i].Timestamp, values[i].Hl2OrValue());
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        Reset();
    }

    private void Reset()
    {
        _values.Clear();
        _jaw = double.NaN;
        _teeth = double.NaN;
        _lips = double.NaN;
    }
}

public static partial class Alligator
{
    /// <summary>
    /// Creates a buffer list for Alligator calculations.
    /// </summary>
    /// <param name="source">Time-series values to transform.</param>
    /// <param name="jawPeriods">Lookback periods for the Jaw line. Default is 13.</param>
    /// <param name="jawOffset">Offset periods for the Jaw line. Default is 8.</param>
    /// <param name="teethPeriods">Lookback periods for the Teeth line. Default is 8.</param>
    /// <param name="teethOffset">Offset periods for the Teeth line. Default is 5.</param>
    /// <param name="lipsPeriods">Lookback periods for the Lips line. Default is 5.</param>
    /// <param name="lipsOffset">Offset periods for the Lips line. Default is 3.</param>
    /// <returns>An AlligatorList instance pre-populated with historical data.</returns>
    /// <exception cref="ArgumentNullException">Thrown when source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static AlligatorList ToAlligatorList(
        this IReadOnlyList<IReusable> source,
        int jawPeriods = 13,
        int jawOffset = 8,
        int teethPeriods = 8,
        int teethOffset = 5,
        int lipsPeriods = 5,
        int lipsOffset = 3)
        => new(jawPeriods, jawOffset, teethPeriods, teethOffset, lipsPeriods, lipsOffset) { source };
}
