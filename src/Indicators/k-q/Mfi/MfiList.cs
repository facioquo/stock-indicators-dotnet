namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Money Flow Index (MFI) from incremental bars.
/// </summary>
public class MfiList : BufferList<MfiResult>, IIncrementFromBar
{
    private readonly MfiState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="MfiList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public MfiList(int lookbackPeriods = 14)
    {
        Mfi.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _state = new MfiState(lookbackPeriods);

        Name = $"MFI({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MfiList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public MfiList(int lookbackPeriods, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        double mfi = _state.Increment(TotalCount, bar);

        AddInternal(new MfiResult(bar.Timestamp, mfi.NaN2Null()));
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
}

public static partial class Mfi
{
    /// <summary>
    /// Creates a buffer list for Money Flow Index (MFI) calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static MfiList ToMfiList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => new(lookbackPeriods) { bars };
}
