namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Detrended Price Oscillator (DPO) from incremental reusable values.
/// </summary>
/// <remarks>
/// DPO calculation at any position relies on data values before and after it in the timeline.
/// Therefore, it can only be calculated after sufficient subsequent data arrives and is
/// retroactively updated. For incremental processing, DPO values are initially null
/// (incalculable) and are updated as enough data becomes available with an offset delay.
/// Results maintain 1:1 correspondence with inputs.
/// </remarks>
public class DpoList : BufferList<DpoResult>, IIncrementFromChain
{
    private readonly int _offset;
    private readonly Queue<double> _window;

    // input values aligned with the results, read when a later SMA completes their DPO
    private readonly List<double> _values = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="DpoList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public DpoList(int lookbackPeriods)
    {
        Dpo.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _offset = (lookbackPeriods / 2) + 1;
        _window = new(lookbackPeriods);

        Name = $"DPO({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DpoList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public DpoList(int lookbackPeriods, IReadOnlyList<IReusable> values)
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _window.Update(LookbackPeriods, value);
        _values.Add(value);
        AddInternal(new DpoResult(timestamp));

        // the SMA through this period completes the DPO of the period offset back
        int target = Count - 1 - _offset;
        if (target >= 0)
        {
            double? sma = _window.Average(LookbackPeriods).NaN2Null();
            UpdateInternal(target, new DpoResult(this[target].Timestamp, _values[target] - sma, sma));
        }
    }

    /// <summary>
    /// Adds a new reusable value to the DPO list.
    /// </summary>
    /// <param name="value">Reusable value to add.</param>
    /// <exception cref="ArgumentNullException">Thrown when the value is null.</exception>
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Add(value.Timestamp, value.Value);
    }

    /// <summary>
    /// Adds a list of reusable values to the DPO list.
    /// </summary>
    /// <param name="values">List of reusable values to add.</param>
    /// <exception cref="ArgumentNullException">Thrown when the values list is null.</exception>
    public void Add(IReadOnlyList<IReusable> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        for (int i = 0; i < values.Count; i++)
        {
            Add(values[i]);
        }
    }

    /// <summary>
    /// Clears the list and resets internal buffers so the instance can be reused.
    /// </summary>
    public override void Clear()
    {
        base.Clear();
        _window.Clear();
        _values.Clear();
    }

    /// <summary>
    /// Synchronizes pruning of internal buffers with the parent list.
    /// </summary>
    protected override void PruneList()
    {
        base.PruneList();
        _values.RemoveRange(0, _values.Count - Count);
    }
}

public static partial class Dpo
{
    /// <summary>
    /// Creates a buffer list for Detrended Price Oscillator (DPO) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static DpoList ToDpoList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 14)
        => new(lookbackPeriods) { source };
}
