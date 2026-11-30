namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Chaikin Oscillator from incremental bars.
/// </summary>
public class ChaikinOscList : BufferList<ChaikinOscResult>, IIncrementFromBar, IChaikinOsc
{
    private readonly ChaikinOscState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChaikinOscList"/> class.
    /// </summary>
    /// <param name="fastPeriods">Number of periods to use for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods to use for the slow EMA.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="slowPeriods"/> is invalid.</exception>
    public ChaikinOscList(int fastPeriods = 3, int slowPeriods = 10)
    {
        ChaikinOsc.Validate(fastPeriods, slowPeriods);
        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;

        _state = new ChaikinOscState(fastPeriods, slowPeriods);

        Name = $"CHAIKINOSC({fastPeriods}, {slowPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChaikinOscList"/> class with initial bars.
    /// </summary>
    /// <param name="fastPeriods">Number of periods to use for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods to use for the slow EMA.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public ChaikinOscList(int fastPeriods, int slowPeriods, IReadOnlyList<IBar> bars)
        : this(fastPeriods, slowPeriods) => Add(bars);

    /// <inheritdoc />
    public int FastPeriods { get; init; }

    /// <inheritdoc />
    public int SlowPeriods { get; init; }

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

public static partial class ChaikinOsc
{
    /// <summary>
    /// Creates a buffer list for Chaikin Oscillator calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="fastPeriods">Number of periods for the fast moving average</param>
    /// <param name="slowPeriods">Number of periods for the slow moving average</param>
    public static ChaikinOscList ToChaikinOscList(
        this IReadOnlyList<IBar> bars,
        int fastPeriods = 3,
        int slowPeriods = 10)
        => new(fastPeriods, slowPeriods) { bars };
}
