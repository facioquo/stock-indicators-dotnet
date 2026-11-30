namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Williams Alligator from incremental reusable values.
/// </summary>
public class AlligatorList : BufferList<AlligatorResult>, IIncrementFromChain, IAlligator
{
    /// <summary>
    /// Use List for O(1) indexing instead of Queue which requires O(n) ElementAt()
    /// </summary>
    private readonly List<double> _inputBuffer;
    private readonly Queue<double> _jawBuffer;
    private readonly Queue<double> _teethBuffer;
    private readonly Queue<double> _lipsBuffer;

    private double? _lastJaw;
    private double? _lastTeeth;
    private double? _lastLips;

    /// <summary>
    /// Track how many total values we've seen
    /// </summary>
    private int _count;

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

        // Input buffer needs to store enough history for the largest (periods + offset)
        // Using List for O(1) indexing instead of Queue
        int maxBuffer = Math.Max(
            jawPeriods + jawOffset,
            Math.Max(teethPeriods + teethOffset, lipsPeriods + lipsOffset));

        _inputBuffer = [with(maxBuffer)];
        _jawBuffer = new Queue<double>(jawPeriods);
        _teethBuffer = new Queue<double>(teethPeriods);
        _lipsBuffer = new Queue<double>(lipsPeriods);

        _count = 0;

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
    public int JawPeriods { get; init; }

    /// <inheritdoc/>
    public int JawOffset { get; init; }

    /// <inheritdoc/>
    public int TeethPeriods { get; init; }

    /// <inheritdoc/>
    public int TeethOffset { get; init; }

    /// <inheritdoc/>
    public int LipsPeriods { get; init; }

    /// <inheritdoc/>
    public int LipsOffset { get; init; }

    /// <summary>
    /// Adds a new value to the Alligator list.
    /// </summary>
    /// <param name="timestamp">Timestamp of the value.</param>
    /// <param name="value">Value to add.</param>
    public void Add(DateTime timestamp, double value)
    {
        // Add to input buffer (List for O(1) indexing)
        int maxNeeded = Math.Max(
            JawPeriods + JawOffset,
            Math.Max(TeethPeriods + TeethOffset, LipsPeriods + LipsOffset));

        _inputBuffer.Add(value);

        // Keep buffer size bounded - remove oldest value if we exceed capacity
        if (_inputBuffer.Count > maxNeeded)
        {
            _inputBuffer.RemoveAt(0);
        }

        _count++;

        double? jaw = null;
        double? teeth = null;
        double? lips = null;

        // each line is an SMMA of the value its offset periods ago
        if (_count > JawOffset)
        {
            jaw = _lastJaw = Increment(
                _jawBuffer, JawPeriods, _lastJaw, _inputBuffer[^(JawOffset + 1)]);
        }

        if (_count > TeethOffset)
        {
            teeth = _lastTeeth = Increment(
                _teethBuffer, TeethPeriods, _lastTeeth, _inputBuffer[^(TeethOffset + 1)]);
        }

        if (_count > LipsOffset)
        {
            lips = _lastLips = Increment(
                _lipsBuffer, LipsPeriods, _lastLips, _inputBuffer[^(LipsOffset + 1)]);
        }

        AddInternal(new AlligatorResult(timestamp, jaw, teeth, lips));
    }

    /// <summary>
    /// Advances one SMMA line, re-seeding it as an SMA after warmup or a NaN gap.
    /// </summary>
    /// <param name="buffer">Rolling window of the line's offset values.</param>
    /// <param name="periods">Smoothing periods for the line.</param>
    /// <param name="last">Prior line value, or null at the start or after a gap.</param>
    /// <param name="value">Offset value for this period.</param>
    /// <returns>The line value, or null while incalculable.</returns>
    private static double? Increment(
        Queue<double> buffer, int periods, double? last, double value)
    {
        buffer.Update(periods, value);

        if (buffer.Count < periods)
        {
            return null;
        }

        double smma = last is null
            ? buffer.Average(periods)
            : ((last.Value * (periods - 1)) + value) / periods;

        return smma.NaN2Null();
    }

    /// <inheritdoc />
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        // Prefer HL2 when source is IBar (Alligator specification)
        Add(value.Timestamp, value.Hl2OrValue());
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IReusable> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        for (int i = 0; i < values.Count; i++)
        {
            IReusable v = values[i];
            // Prefer HL2 when source is IBar (Alligator specification)
            Add(v.Timestamp, v.Hl2OrValue());
        }
    }

    /// <summary>
    /// Clears the list and resets internal buffers so the instance can be reused.
    /// </summary>
    public override void Clear()
    {
        base.Clear();

        _inputBuffer.Clear();
        _jawBuffer.Clear();
        _teethBuffer.Clear();
        _lipsBuffer.Clear();

        _lastJaw = null;
        _lastTeeth = null;
        _lastLips = null;

        _count = 0;
    }
}

/// <summary>
/// EXTENSION METHODS
/// </summary>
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
