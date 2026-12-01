namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Average True Range (ATR) from incremental bars.
/// </summary>
public class AtrList : BufferList<AtrResult>, IIncrementFromBar, IAtr
{
    private readonly AtrState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="AtrList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public AtrList(int lookbackPeriods)
    {
        Atr.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _state = new AtrState(lookbackPeriods);

        Name = $"ATR({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AtrList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public AtrList(int lookbackPeriods, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        AddInternal(_state.Increment(
            TotalCount, bar.Timestamp, (double)bar.High, (double)bar.Low, (double)bar.Close));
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

public static partial class Atr
{
    /// <summary>
    /// Creates a buffer list for Average True Range calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static AtrList ToAtrList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => new(lookbackPeriods) { bars };
}
