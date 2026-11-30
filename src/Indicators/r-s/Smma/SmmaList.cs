namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Smoothed Moving Average (SMMA) from incremental reusable values.
/// </summary>
public class SmmaList : BufferList<SmmaResult>, IIncrementFromChain, ISmma
{
    private double? _previousSmma;
    private readonly Queue<double> _buffer;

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
        _previousSmma = null;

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
    public int LookbackPeriods { get; init; }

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

        double smma = _previousSmma is null

            // re/initialize as SMA
            ? _buffer.Average(LookbackPeriods)

            // normal SMMA calculation
            : ((_previousSmma.Value * (LookbackPeriods - 1)) + value) / LookbackPeriods;

        _previousSmma = smma.NaN2Null();
        AddInternal(new SmmaResult(timestamp, _previousSmma));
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
        _previousSmma = null;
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
