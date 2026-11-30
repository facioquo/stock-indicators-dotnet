namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Rolling Pivot Points from incremental bars.
/// </summary>
public class RollingPivotsList : BufferList<RollingPivotsResult>, IIncrementFromBar
{
    private readonly RollingPivotsState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="RollingPivotsList"/> class.
    /// </summary>
    /// <param name="windowPeriods">Number of periods in the rolling window.</param>
    /// <param name="offsetPeriods">Number of periods to offset the window.</param>
    /// <param name="pointType">Type of pivot point calculation to use.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="pointType"/> is invalid.</exception>
    public RollingPivotsList(
        int windowPeriods = 20,
        int offsetPeriods = 0,
        PivotPointType pointType = PivotPointType.Standard)
    {
        RollingPivots.Validate(windowPeriods, offsetPeriods);
        WindowPeriods = windowPeriods;
        OffsetPeriods = offsetPeriods;
        PointType = pointType;
        _state = new RollingPivotsState(windowPeriods, offsetPeriods, pointType);

        Name = FormattableString.Invariant($"ROLLINGPIVOTS({windowPeriods}, {offsetPeriods}, {pointType})");
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RollingPivotsList"/> class with initial bars.
    /// </summary>
    /// <param name="windowPeriods">Number of periods in the rolling window.</param>
    /// <param name="offsetPeriods">Number of periods to offset the window.</param>
    /// <param name="pointType">Type of pivot point calculation to use.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public RollingPivotsList(
        int windowPeriods,
        int offsetPeriods,
        PivotPointType pointType,
        IReadOnlyList<IBar> bars)
        : this(windowPeriods, offsetPeriods, pointType) => Add(bars);

    /// <inheritdoc />
    public int WindowPeriods { get; }

    /// <inheritdoc />
    public int OffsetPeriods { get; }

    /// <inheritdoc />
    public PivotPointType PointType { get; }

    /// <summary>
    /// Gets the deterministic warmup period (WindowPeriods + OffsetPeriods), i.e., the number
    /// of initial items that produce null results before the first valid pivot point.
    /// </summary>
    public int LookbackPeriods => WindowPeriods + OffsetPeriods;

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        AddInternal(RollingPivots.ToResult(bar.Timestamp, _state.Increment(TotalCount, bar)));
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

public static partial class RollingPivots
{
    /// <summary>
    /// Creates a buffer list for Rolling Pivot Points calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="windowPeriods">Number of periods in the rolling window</param>
    /// <param name="offsetPeriods">Number of periods to offset</param>
    /// <param name="pointType">Type of pivot point calculation</param>
    public static RollingPivotsList ToRollingPivotsList(
        this IReadOnlyList<IBar> bars,
        int windowPeriods = 20,
        int offsetPeriods = 0,
        PivotPointType pointType = PivotPointType.Standard)
        => new(windowPeriods, offsetPeriods, pointType) { bars };
}
