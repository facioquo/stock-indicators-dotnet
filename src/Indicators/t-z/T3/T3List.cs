namespace FacioQuo.Stock.Indicators;

/// <summary>
/// T3 Moving Average from incremental reusable values.
/// </summary>
public class T3List : BufferList<T3Result>, IIncrementFromChain, IT3
{
    private T3Result? _prior;

    /// <summary>
    /// Initializes a new instance of the <see cref="T3List"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="volumeFactor">Volume factor for the calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="volumeFactor"/> is invalid.</exception>
    public T3List(
        int lookbackPeriods = 5,
        double volumeFactor = 0.7
    )
    {
        T3.Validate(lookbackPeriods, volumeFactor);
        LookbackPeriods = lookbackPeriods;
        VolumeFactor = volumeFactor;
        K = 2d / (lookbackPeriods + 1);
        (C1, C2, C3, C4) = T3.Coefficients(volumeFactor);

        Name = FormattableString.Invariant($"T3({lookbackPeriods}, {volumeFactor})");
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="T3List"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="volumeFactor">Volume factor for the calculation.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public T3List(
        int lookbackPeriods,
        double volumeFactor,
        IReadOnlyList<IReusable> values
    )
        : this(lookbackPeriods, volumeFactor) => Add(values);

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc/>
    public double VolumeFactor { get; init; }

    /// <inheritdoc/>
    public double K { get; private init; }

    /// <inheritdoc/>
    public double C1 { get; private init; }

    /// <inheritdoc/>
    public double C2 { get; private init; }

    /// <inheritdoc/>
    public double C3 { get; private init; }

    /// <inheritdoc/>
    public double C4 { get; private init; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _prior = this.Increment(timestamp, value, _prior);
        AddInternal(_prior);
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
        _prior = null;
    }
}

public static partial class T3
{
    /// <summary>
    /// Creates a buffer list for T3 calculations.
    /// </summary>
    /// <param name="source">Source list of reusable values.</param>
    /// <param name="lookbackPeriods">Number of lookback periods.</param>
    /// <param name="volumeFactor">Volume smoothing factor.</param>
    /// <returns>A buffer list for T3 calculations.</returns>
    public static T3List ToT3List(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 5,
        double volumeFactor = 0.7)
        => new(lookbackPeriods, volumeFactor) { source };
}
