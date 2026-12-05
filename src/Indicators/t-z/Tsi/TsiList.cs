namespace FacioQuo.Stock.Indicators;

/// <summary>
/// True Strength Index (TSI) from incremental reusable values.
/// </summary>
public class TsiList : BufferList<TsiResult>, IIncrementFromChain, ITsi
{
    private readonly TsiState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="TsiList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the lookback calculation.</param>
    /// <param name="smoothPeriods">Number of periods for the smoothing calculation.</param>
    /// <param name="signalPeriods">Number of periods for the signal calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="signalPeriods"/> is invalid.</exception>
    public TsiList(
        int lookbackPeriods = 25,
        int smoothPeriods = 13,
        int signalPeriods = 7)
    {
        Tsi.Validate(lookbackPeriods, smoothPeriods, signalPeriods);

        LookbackPeriods = lookbackPeriods;
        SmoothPeriods = smoothPeriods;
        SignalPeriods = signalPeriods;

        _state = new TsiState(lookbackPeriods, smoothPeriods, signalPeriods);

        Name = $"TSI({lookbackPeriods}, {smoothPeriods}, {signalPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TsiList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the lookback calculation.</param>
    /// <param name="smoothPeriods">Number of periods for the smoothing calculation.</param>
    /// <param name="signalPeriods">Number of periods for the signal calculation.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public TsiList(
        int lookbackPeriods,
        int smoothPeriods,
        int signalPeriods,
        IReadOnlyList<IReusable> values)
        : this(lookbackPeriods, smoothPeriods, signalPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public int SmoothPeriods { get; }

    /// <inheritdoc />
    public int SignalPeriods { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        (double tsi, double signal) = _state.Increment(TotalCount, value);

        AddInternal(new TsiResult(
            Timestamp: timestamp,
            Tsi: tsi.NaN2Null(),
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
            Add(values[i].Timestamp, values[i].Value);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _state.Reset();
    }
}

public static partial class Tsi
{
    /// <summary>
    /// Creates a buffer list for True Strength Index (TSI) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="smoothPeriods">Number of periods for smoothing</param>
    /// <param name="signalPeriods">Number of periods for the signal line</param>
    public static TsiList ToTsiList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 25,
        int smoothPeriods = 13,
        int signalPeriods = 7)
        => new(lookbackPeriods, smoothPeriods, signalPeriods) { source };
}
