namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Kaufman's Adaptive Moving Average (KAMA) from incremental reusable values.
/// </summary>
public class KamaList : BufferList<KamaResult>, IIncrementFromChain, IKama
{
    private readonly RollingWindow<double> _buffer;
    private readonly double _scFast;
    private readonly double _scSlow;
    private double _prevKama = double.NaN;

    /// <summary>
    /// Initializes a new instance of the <see cref="KamaList"/> class.
    /// </summary>
    /// <param name="erPeriods">Number of periods for the Efficiency Ratio (ER).</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="slowPeriods"/> is invalid.</exception>
    public KamaList(
        int erPeriods = 10,
        int fastPeriods = 2,
        int slowPeriods = 30
    )
    {
        Kama.Validate(erPeriods, fastPeriods, slowPeriods);

        ErPeriods = erPeriods;
        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;

        _scFast = 2d / (fastPeriods + 1);
        _scSlow = 2d / (slowPeriods + 1);

        _buffer = new RollingWindow<double>(erPeriods + 1);

        Name = $"KAMA({erPeriods}, {fastPeriods}, {slowPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="KamaList"/> class with initial reusable values.
    /// </summary>
    /// <param name="erPeriods">Number of periods for the Efficiency Ratio (ER).</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public KamaList(
        int erPeriods,
        int fastPeriods,
        int slowPeriods,
        IReadOnlyList<IReusable> values
    )
        : this(erPeriods, fastPeriods, slowPeriods) => Add(values);

    /// <inheritdoc />
    public int ErPeriods { get; }

    /// <inheritdoc />
    public int FastPeriods { get; }

    /// <inheritdoc />
    public int SlowPeriods { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        // restart after a NaN
        if (double.IsNaN(value))
        {
            _buffer.Clear();
            _prevKama = double.NaN;
            AddInternal(new KamaResult(timestamp));
            return;
        }

        _buffer.Add(value);

        if (_buffer.Count < ErPeriods)
        {
            AddInternal(new KamaResult(timestamp));
            return;
        }

        // without a prior KAMA, re/initialize to the value
        double er = double.NaN;
        double kama = value;

        if (_buffer.Count > ErPeriods && !double.IsNaN(_prevKama))
        {
            ReadOnlySpan<double> window = _buffer.Span;
            double change = Math.Abs(value - window[0]);

            double sumPv = 0;
            for (int p = 1; p < window.Length; p++)
            {
                sumPv += Math.Abs(window[p] - window[p - 1]);
            }

            (er, kama) = Kama.Increment(_scFast, _scSlow, _prevKama, value, change, sumPv);
        }

        AddInternal(new KamaResult(
            Timestamp: timestamp,
            Er: er.NaN2Null(),
            Kama: kama.NaN2Null()));

        _prevKama = kama;
    }

    /// <inheritdoc />
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Add(value.Timestamp, value.Value);
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IReusable> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        for (int i = 0; i < values.Count; i++)
        {
            Add(values[i].Timestamp, values[i].Value);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _buffer.Clear();
        _prevKama = double.NaN;
    }
}

public static partial class Kama
{
    /// <summary>
    /// Creates a buffer list for Kaufman's Adaptive Moving Average (KAMA) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="erPeriods">Number of periods for efficiency ratio</param>
    /// <param name="fastPeriods">Number of periods for the fast moving average</param>
    /// <param name="slowPeriods">Number of periods for the slow moving average</param>
    public static KamaList ToKamaList(
        this IReadOnlyList<IReusable> source,
        int erPeriods = 10,
        int fastPeriods = 2,
        int slowPeriods = 30)
        => new(erPeriods, fastPeriods, slowPeriods) { source };
}
