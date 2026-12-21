namespace FacioQuo.Stock.Indicators;

/// <summary>
/// MESA Adaptive Moving Average (MAMA) from incremental reusable values.
/// </summary>
public class MamaList : BufferList<MamaResult>, IIncrementFromChain, IMama
{
    // steps kept after pruning: the calculation looks back 6 periods
    private const int MinBufferSize = 7;
    private const int MaxBufferSize = 1000;

    private readonly MamaState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="MamaList"/> class.
    /// </summary>
    /// <param name="fastLimit">Fast limit for the MAMA calculation.</param>
    /// <param name="slowLimit">Slow limit for the MAMA calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="slowLimit"/> is invalid.</exception>
    public MamaList(
        double fastLimit = 0.5,
        double slowLimit = 0.05)
    {
        Mama.Validate(fastLimit, slowLimit);

        FastLimit = fastLimit;
        SlowLimit = slowLimit;
        _state = new MamaState(fastLimit, slowLimit);

        Name = $"MAMA({fastLimit}, {slowLimit})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MamaList"/> class with initial reusable values.
    /// </summary>
    /// <param name="fastLimit">Fast limit for the MAMA calculation.</param>
    /// <param name="slowLimit">Slow limit for the MAMA calculation.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public MamaList(
        double fastLimit,
        double slowLimit,
        IReadOnlyList<IReusable> values)
        : this(fastLimit, slowLimit) => Add(values);

    /// <inheritdoc />
    public double FastLimit { get; }

    /// <inheritdoc />
    public double SlowLimit { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        (double mama, double fama) = _state.Increment(value);

        if (_state.Count > MaxBufferSize)
        {
            _state.KeepLast(MinBufferSize);
        }

        AddInternal(new MamaResult(timestamp, mama.NaN2Null(), fama.NaN2Null()));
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
    protected override void PruneList()
    {
        _state.KeepLast(MinBufferSize);
        base.PruneList();
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _state.Reset();
    }
}

public static partial class Mama
{
    /// <summary>
    /// Creates a buffer list for MESA Adaptive Moving Average (MAMA) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="fastLimit">Fast limit parameter</param>
    /// <param name="slowLimit">Slow limit parameter</param>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static MamaList ToMamaList(
        this IReadOnlyList<IReusable> source,
        double fastLimit = 0.5,
        double slowLimit = 0.05)
        => new(fastLimit, slowLimit) { source };
}
