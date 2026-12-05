namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Slope and linear regression from incremental reusable values.
/// </summary>
public class SlopeList : BufferList<SlopeResult>, IIncrementFromChain, ISlope
{
    private readonly Queue<double> _buffer;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlopeList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public SlopeList(int lookbackPeriods)
    {
        Slope.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _buffer = new Queue<double>(lookbackPeriods);

        Name = $"SLOPE({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SlopeList"/> class with initial values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public SlopeList(
        int lookbackPeriods,
        IReadOnlyList<IReusable> values)
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _buffer.Update(LookbackPeriods, value);

        if (_buffer.Count < LookbackPeriods)
        {
            AddInternal(new SlopeResult(timestamp));
            return;
        }

        (double slope, double intercept, double stdDev, double rSquared)
            = Slope.Increment(_buffer, LookbackPeriods, TotalCount);

        AddInternal(new SlopeResult(
            Timestamp: timestamp,
            Slope: slope.NaN2Null(),
            Intercept: intercept.NaN2Null(),
            StdDev: stdDev.NaN2Null(),
            RSquared: rSquared.NaN2Null(),
            Line: null));

        // repaint the line over the window, as the static series does for its last window
        UpdateLineValues();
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
        _buffer.Clear();
    }

    /// <summary>
    /// Updates Line values for the last LookbackPeriods results using the most recent slope/intercept.
    /// </summary>
    private void UpdateLineValues()
    {
        // positions count pruned results, so the window does not depend on MaxListSize
        int total = TotalCount;
        SlopeResult last = this[^1];

        // the value that just left the window loses its line, unless it was pruned
        int exited = total - LookbackPeriods - 1 - PrunedCount;
        if (exited >= 0 && this[exited].Line is not null)
        {
            UpdateInternal(exited, this[exited] with { Line = null });
        }

        for (int p = Math.Max(0, total - LookbackPeriods - PrunedCount); p < Count; p++)
        {
            int globalIndex = PrunedCount + p;
            decimal? line = DeMath.ToDecimal(((last.Slope * (globalIndex + 1)) + last.Intercept).NaN2Null());
            UpdateInternal(p, this[p] with { Line = line });
        }
    }
}

public static partial class Slope
{
    /// <summary>
    /// Creates a buffer list for Slope calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static SlopeList ToSlopeList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 14)
        => new(lookbackPeriods) { source };
}
