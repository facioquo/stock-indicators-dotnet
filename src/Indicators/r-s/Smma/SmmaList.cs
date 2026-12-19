namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Smoothed Moving Average (SMMA) from incremental reusable values.
/// </summary>
public partial class SmmaList : BufferList<SmmaResult>, IIncrementFromChain, ISmma
{
    [SnapshotWindow(nameof(LookbackPeriods))]
    private readonly Queue<double> _buffer;

    private double _previousSmma = double.NaN;

    /// <summary>
    /// Initializes a new instance of the <see cref="SmmaList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public SmmaList(
        int lookbackPeriods
    )
    {
        Smma.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _buffer = new Queue<double>(lookbackPeriods);

        Name = $"SMMA({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SmmaList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public SmmaList(
        int lookbackPeriods,
        IReadOnlyList<IReusable> values
    )
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _buffer.Update(LookbackPeriods, value);

        // add nulls for incalculable periods
        if (_buffer.Count < LookbackPeriods)
        {
            AddInternal(new SmmaResult(timestamp));
            return;
        }

        // re/initialize as SMA after warmup or a NaN gap
        _previousSmma = double.IsNaN(_previousSmma)
            ? _buffer.Average(LookbackPeriods)
            : Smma.Increment(LookbackPeriods, _previousSmma, value);

        AddInternal(new SmmaResult(timestamp, _previousSmma.NaN2Null()));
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
        _previousSmma = double.NaN;
    }
}

public static partial class Smma
{
    /// <summary>
    /// Creates a buffer list for Smoothed Moving Average (SMMA) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static SmmaList ToSmmaList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods)
        => new(lookbackPeriods) { source };
}
