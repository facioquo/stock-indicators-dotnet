namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Hurst Exponent from incremental reusable values.
/// </summary>
public class HurstList : BufferList<HurstResult>, IIncrementFromChain, IHurst
{
    private readonly Queue<double> _buffer;
    private readonly double[] _returns;
    private readonly double[] _alCorrections;

    /// <summary>
    /// Initializes a new instance of the <see cref="HurstList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods to look back for the calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public HurstList(int lookbackPeriods)
    {
        Hurst.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _buffer = new Queue<double>(lookbackPeriods + 1);
        _returns = new double[lookbackPeriods];
        _alCorrections = Hurst.PrecomputeAlCorrections(lookbackPeriods);

        Name = $"HURST({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HurstList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods to look back for the calculation.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public HurstList(int lookbackPeriods, IReadOnlyList<IReusable> values)
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _buffer.Update(LookbackPeriods + 1, value);

        (double h, double hAl) = Hurst.Increment(_buffer, _returns, _alCorrections);

        AddInternal(new HurstResult(timestamp, h.NaN2Null(), hAl.NaN2Null()));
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
}

public static partial class Hurst
{
    /// <summary>
    /// Creates a buffer list for Hurst Exponent calculations.
    /// </summary>
    /// <param name="source">Historical reusable values.</param>
    /// <param name="lookbackPeriods">Number of periods for Hurst calculation.</param>
    /// <returns>An initialized <see cref="HurstList" />.</returns>
    public static HurstList ToHurstList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 100)
        => new(lookbackPeriods) { source };
}
