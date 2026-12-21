namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Hilbert Transform Instantaneous Trendline (HTL) from incremental reusable values.
/// </summary>
public class HtTrendlineList : BufferList<HtlResult>, IIncrementFromChain
{
    // steps kept after pruning: the dominant cycle window reaches back up to 50 values
    private const int MinBufferSize = 50;
    private const int MaxBufferSize = 1000;

    private readonly HtTrendlineState _state = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="HtTrendlineList"/> class.
    /// </summary>
    public HtTrendlineList()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HtTrendlineList"/> class with initial reusable values.
    /// </summary>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public HtTrendlineList(IReadOnlyList<IReusable> values)
        : this() => Add(values);

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        (int dcPeriods, double trendline, double smoothPrice) = _state.Increment(value);

        if (_state.Count > MaxBufferSize)
        {
            _state.KeepLast(MinBufferSize);
        }

        AddInternal(new HtlResult(
            Timestamp: timestamp,
            DcPeriods: dcPeriods > 0 ? dcPeriods : null,
            Trendline: trendline.NaN2Null(),
            SmoothPrice: smoothPrice.NaN2Null()));
    }

    /// <inheritdoc />
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Add(value.Timestamp, value.Hl2OrValue());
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

public static partial class HtTrendline
{
    /// <summary>
    /// Creates a buffer list for Hilbert Transform Instantaneous Trendline (HTL) calculations.
    /// </summary>
    /// <param name="source">Source reusable values.</param>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static HtTrendlineList ToHtTrendlineList(
        this IReadOnlyList<IReusable> source)
        => new() { source };
}
