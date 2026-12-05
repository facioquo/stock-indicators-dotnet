namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Ultimate Oscillator from incremental bars.
/// </summary>
public class UltimateList : BufferList<UltimateResult>, IIncrementFromBar, IUltimate
{
    private readonly UltimateState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="UltimateList"/> class.
    /// </summary>
    /// <param name="shortPeriods">Number of short periods.</param>
    /// <param name="middlePeriods">Number of middle periods.</param>
    /// <param name="longPeriods">Number of long periods.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="longPeriods"/> is invalid.</exception>
    public UltimateList(
        int shortPeriods = 7,
        int middlePeriods = 14,
        int longPeriods = 28)
    {
        Ultimate.Validate(shortPeriods, middlePeriods, longPeriods);
        ShortPeriods = shortPeriods;
        MiddlePeriods = middlePeriods;
        LongPeriods = longPeriods;

        _state = new UltimateState(shortPeriods, middlePeriods, longPeriods);

        Name = $"ULTIMATE({shortPeriods}, {middlePeriods}, {longPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UltimateList"/> class with initial bars.
    /// </summary>
    /// <param name="shortPeriods">Number of short periods.</param>
    /// <param name="middlePeriods">Number of middle periods.</param>
    /// <param name="longPeriods">Number of long periods.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public UltimateList(
        int shortPeriods,
        int middlePeriods,
        int longPeriods,
        IReadOnlyList<IBar> bars)
        : this(shortPeriods, middlePeriods, longPeriods) => Add(bars);

    /// <inheritdoc />
    public int ShortPeriods { get; init; }

    /// <inheritdoc />
    public int MiddlePeriods { get; init; }

    /// <inheritdoc />
    public int LongPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        double ultimate = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);

        AddInternal(new UltimateResult(bar.Timestamp, ultimate.NaN2Null()));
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

public static partial class Ultimate
{
    /// <summary>
    /// Creates a buffer list for Ultimate Oscillator calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="shortPeriods">Number of periods for short calculation</param>
    /// <param name="middlePeriods">Number of periods for middle calculation</param>
    /// <param name="longPeriods">Number of periods for long calculation</param>
    public static UltimateList ToUltimateList(
        this IReadOnlyList<IBar> bars,
        int shortPeriods = 7,
        int middlePeriods = 14,
        int longPeriods = 28)
        => new(shortPeriods, middlePeriods, longPeriods) { bars };
}
