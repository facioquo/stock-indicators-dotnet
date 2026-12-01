namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Choppiness Index (CHOP) from incremental bars.
/// </summary>
public class ChopList : BufferList<ChopResult>, IIncrementFromBar, IChop
{
    private readonly ChopState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChopList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public ChopList(int lookbackPeriods = 14)
    {
        Chop.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _state = new ChopState(lookbackPeriods);

        Name = $"CHOP({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChopList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public ChopList(int lookbackPeriods, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        AddInternal(new ChopResult(
            bar.Timestamp,
            _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close)));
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

public static partial class Chop
{
    /// <summary>
    /// Creates a buffer list for Choppiness Index (CHOP) calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static ChopList ToChopList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => new(lookbackPeriods) { bars };
}
