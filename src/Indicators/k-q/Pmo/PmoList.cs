namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Price Momentum Oscillator (PMO) from incremental reusable values.
/// </summary>
public class PmoList : BufferList<PmoResult>, IIncrementFromChain, IPmo
{
    private readonly PmoState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="PmoList"/> class.
    /// </summary>
    /// <param name="timePeriods">Number of periods for the time span.</param>
    /// <param name="smoothPeriods">Number of periods for smoothing.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="signalPeriods"/> is invalid.</exception>
    public PmoList(
        int timePeriods = 35,
        int smoothPeriods = 20,
        int signalPeriods = 10)
    {
        Pmo.Validate(timePeriods, smoothPeriods, signalPeriods);

        TimePeriods = timePeriods;
        SmoothPeriods = smoothPeriods;
        SignalPeriods = signalPeriods;

        _state = new PmoState(timePeriods, smoothPeriods, signalPeriods);

        Name = $"PMO({timePeriods}, {smoothPeriods}, {signalPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PmoList"/> class with initial reusable values.
    /// </summary>
    /// <param name="timePeriods">Number of periods for the time span.</param>
    /// <param name="smoothPeriods">Number of periods for smoothing.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public PmoList(
        int timePeriods,
        int smoothPeriods,
        int signalPeriods,
        IReadOnlyList<IReusable> values)
        : this(timePeriods, smoothPeriods, signalPeriods) => Add(values);

    /// <inheritdoc />
    public int TimePeriods { get; }

    /// <inheritdoc />
    public int SmoothPeriods { get; }

    /// <inheritdoc />
    public int SignalPeriods { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        (double pmo, double signal) = _state.Increment(value);

        AddInternal(new PmoResult(
            Timestamp: timestamp,
            Pmo: pmo.NaN2Null(),
            Signal: signal.NaN2Null()));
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
            Add(values[i]);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _state.Reset();
    }
}

public static partial class Pmo
{
    /// <summary>
    /// Creates a buffer list for Price Momentum Oscillator (PMO) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="timePeriods">Number of time periods</param>
    /// <param name="smoothPeriods">Number of periods for smoothing</param>
    /// <param name="signalPeriods">Number of periods for the signal line</param>
    public static PmoList ToPmoList(
        this IReadOnlyList<IReusable> source,
        int timePeriods = 35,
        int smoothPeriods = 20,
        int signalPeriods = 10)
        => new(timePeriods, smoothPeriods, signalPeriods) { source };
}
