namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Fisher Transform from incremental reusable values.
/// </summary>
public class FisherTransformList : BufferList<FisherTransformResult>, IIncrementFromChain, IFisherTransform
{
    private readonly Queue<double> _priceBuffer;
    private double _previousXv;

    /// <summary>
    /// Initializes a new instance of the <see cref="FisherTransformList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public FisherTransformList(
        int lookbackPeriods = 10
    )
    {
        FisherTransform.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _priceBuffer = new Queue<double>(lookbackPeriods);
        _previousXv = 0;

        Name = $"FISHERTRANSFORM({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FisherTransformList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public FisherTransformList(
        int lookbackPeriods,
        IReadOnlyList<IReusable> values
    )
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _priceBuffer.Update(LookbackPeriods, value);

        // min/max in lookback period, NaN when the window holds a NaN
        double minPrice = value;
        double maxPrice = value;

        foreach (double price in _priceBuffer)
        {
            minPrice = Math.Min(price, minPrice);
            maxPrice = Math.Max(price, maxPrice);
        }

        double prevFisher = Count > 0 ? this[^1].Fisher : double.NaN;

        (_previousXv, double fisher) = FisherTransform.Increment(
            value, minPrice, maxPrice, _previousXv, prevFisher);

        AddInternal(new(
            Timestamp: timestamp,
            Fisher: fisher,
            Trigger: prevFisher.NaN2Null()));
    }

    /// <inheritdoc />
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        // prefer HL2 when source is an IBar (Fisher Transform specification)
        Add(value.Timestamp, value.Hl2OrValue());
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IReusable> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        for (int i = 0; i < values.Count; i++)
        {
            IReusable v = values[i];
            // prefer HL2 when source is an IBar (Fisher Transform specification)
            Add(v.Timestamp, v.Hl2OrValue());
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _priceBuffer.Clear();
        _previousXv = 0;
    }
}

public static partial class FisherTransform
{
    /// <summary>
    /// Creates a buffer list for Fisher Transform calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static FisherTransformList ToFisherTransformList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 10)
        => new(lookbackPeriods) { source };
}
