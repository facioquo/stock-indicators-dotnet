namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Pivot Points from incremental bars.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="PivotPointsList"/> class.
/// </remarks>
/// <param name="windowSize">Size of the window for pivot point calculation.</param>
/// <param name="pointType">Type of pivot point calculation to use.</param>
public class PivotPointsList(
    BarInterval windowSize = BarInterval.Month,
    PivotPointType pointType = PivotPointType.Standard) : BufferList<PivotPointsResult>, IIncrementFromBar, IPivotPoints
{
    private readonly PivotPointsState _state = new(windowSize, pointType);

    /// <summary>
    /// Initializes a new instance of the <see cref="PivotPointsList"/> class with initial bars.
    /// </summary>
    /// <param name="windowSize">Size of the window for pivot point calculation.</param>
    /// <param name="pointType">Type of pivot point calculation to use.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public PivotPointsList(
        BarInterval windowSize,
        PivotPointType pointType,
        IReadOnlyList<IBar> bars)
        : this(windowSize, pointType) => Add(bars);

    /// <inheritdoc />
    public BarInterval WindowSize { get; init; } = windowSize;

    /// <inheritdoc />
    public PivotPointType PointType { get; init; } = pointType;

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        AddInternal(PivotPoints.ToResult(bar.Timestamp, _state.Increment(bar)));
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

public static partial class PivotPoints
{
    /// <summary>
    /// Creates a buffer list for Pivot Points calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="windowSize">Size of the window for pivot point calculation.</param>
    /// <param name="pointType">Type of pivot point calculation to use.</param>
    /// <returns>A new <see cref="PivotPointsList"/> instance.</returns>
    public static PivotPointsList ToPivotPointsList(
        this IReadOnlyList<IBar> bars,
        BarInterval windowSize = BarInterval.Month,
        PivotPointType pointType = PivotPointType.Standard)
        => new(windowSize, pointType) { bars };
}
