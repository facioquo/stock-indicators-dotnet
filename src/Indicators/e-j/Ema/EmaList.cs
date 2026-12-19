namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Exponential Moving Average (EMA) from incremental reusable values.
/// </summary>
public partial class EmaList : BufferList<EmaResult>, IIncrementFromChain, IEma
{
    [SnapshotWindow(nameof(LookbackPeriods))]
    private readonly Queue<double> _buffer;

    /// <summary>
    /// Initializes a new instance of the <see cref="EmaList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public EmaList(int lookbackPeriods)
    {
        Ema.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        K = 2d / (lookbackPeriods + 1);

        _buffer = new Queue<double>(lookbackPeriods);

        Name = $"EMA({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EmaList"/> class with initial values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public EmaList(
        int lookbackPeriods,
        IReadOnlyList<IReusable> values)
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public double K { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _buffer.Update(LookbackPeriods, value);

        // add nulls for incalculable periods
        if (TotalCount < LookbackPeriods - 1)
        {
            AddInternal(new EmaResult(timestamp));
            return;
        }

        double? lastEma = TotalCount == 0 ? null : this[^1].Ema;

        double ema = lastEma is null

            // re/initialize as SMA
            ? _buffer.Average(LookbackPeriods)

            // calculate EMA normally
            : Ema.Increment(K, lastEma.Value, value);

        AddInternal(new EmaResult(timestamp, ema.NaN2Null()));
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
    }
}

public static partial class Ema
{
    /// <summary>
    /// Creates a buffer list for Exponential Moving Average (EMA) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static EmaList ToEmaList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods)
        => new(lookbackPeriods) { source };
}
