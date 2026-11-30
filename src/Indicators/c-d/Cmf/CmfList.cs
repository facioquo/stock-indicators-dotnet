namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Chaikin Money Flow (CMF) from incremental bars.
/// </summary>
public class CmfList : BufferList<CmfResult>, IIncrementFromBar, ICmf
{
    private readonly CmfState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="CmfList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public CmfList(int lookbackPeriods = 20)
    {
        Cmf.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _state = new CmfState(lookbackPeriods);

        Name = $"CMF({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CmfList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public CmfList(int lookbackPeriods, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        AddInternal(_state.Increment(bar));
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);

        for (int i = 0; i < bars.Count; i++)
        {
            Add(bars[i]);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _state.Reset();
    }

    // nothing extra to bound; the override stays for public API compatibility
    /// <inheritdoc />
    protected override void PruneList() => base.PruneList();
}

public static partial class Cmf
{
    /// <summary>
    /// Creates a buffer list for Chaikin Money Flow (CMF) calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static CmfList ToCmfList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 20)
        => new(lookbackPeriods) { bars };
}
