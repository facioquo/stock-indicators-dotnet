namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Standard deviation from incremental reusable values.
/// </summary>
public class StdDevList : BufferList<StdDevResult>, IIncrementFromChain, IStdDev
{
    private readonly Queue<double> _buffer;

    /// <summary>
    /// Initializes a new instance of the <see cref="StdDevList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public StdDevList(int lookbackPeriods = 14)
    {
        StdDev.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _buffer = new Queue<double>(lookbackPeriods);

        Name = $"STDDEV({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StdDevList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public StdDevList(int lookbackPeriods, IReadOnlyList<IReusable> values)
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        // Update the rolling buffer
        _buffer.Update(LookbackPeriods, value);

        double mean = double.NaN;
        double stdDev = double.NaN;
        double zScore = double.NaN;

        if (_buffer.Count == LookbackPeriods)
        {
            mean = _buffer.Average(LookbackPeriods);

            double sumSq = 0;
            foreach (double val in _buffer)
            {
                sumSq += (val - mean) * (val - mean);
            }

            stdDev = Math.Sqrt(sumSq / LookbackPeriods);

            zScore = stdDev == 0 ? double.NaN : (value - mean) / stdDev;
        }

        AddInternal(new StdDevResult(
            Timestamp: timestamp,
            StdDev: stdDev.NaN2Null(),
            Mean: mean.NaN2Null(),
            ZScore: zScore.NaN2Null()));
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

public static partial class StdDev
{
    /// <summary>
    /// Creates a buffer list for Standard deviation calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static StdDevList ToStdDevList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 14)
        => new(lookbackPeriods) { source };
}
