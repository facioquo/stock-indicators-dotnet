namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Rolling Pivot Points using a stream hub.
/// </summary>
public static partial class RollingPivots
{
    /// <summary>
    /// Creates a Rolling Pivot Points streaming hub from a bars provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="windowPeriods">Number of periods in the rolling window.</param>
    /// <param name="offsetPeriods">Number of periods to offset the window.</param>
    /// <param name="pointType">Type of pivot point calculation to use.</param>
    /// <returns>An instance of <see cref="RollingPivotsHub"/>.</returns>
    public static RollingPivotsHub ToRollingPivotsHub(
        this IBarProvider<IBar> barProvider,
        int windowPeriods = 20,
        int offsetPeriods = 0,
        PivotPointType pointType = PivotPointType.Standard)
        => new(barProvider, windowPeriods, offsetPeriods, pointType);
}

/// <summary>
/// Streaming hub for Rolling Pivot Points.
/// </summary>
public class RollingPivotsHub
    : StreamHub<IBar, RollingPivotsResult>
{
    private readonly RollingPivotsState _state;

    internal RollingPivotsHub(
        IBarProvider<IBar> provider,
        int windowPeriods,
        int offsetPeriods,
        PivotPointType pointType) : base(provider)
    {
        RollingPivots.Validate(windowPeriods, offsetPeriods);

        WindowPeriods = windowPeriods;
        OffsetPeriods = offsetPeriods;
        PointType = pointType;
        Name = $"ROLLING-PIVOTS({windowPeriods},{offsetPeriods},{pointType})";
        _state = new RollingPivotsState(windowPeriods, offsetPeriods, pointType);

        ValidateCacheSize(windowPeriods + offsetPeriods + 1, Name);
        KeepPruneBoundary(windowPeriods + offsetPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int WindowPeriods { get; }

    /// <inheritdoc/>
    public int OffsetPeriods { get; }

    /// <summary>
    /// Gets the deterministic warmup period (WindowPeriods + OffsetPeriods), i.e., the number
    /// of initial items that produce null results before the first valid pivot point.
    /// </summary>
    public int LookbackPeriods => WindowPeriods + OffsetPeriods;

    /// <inheritdoc/>
    public PivotPointType PointType { get; }

    /// <inheritdoc/>
    protected override (RollingPivotsResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        return (RollingPivots.ToResult(item.Timestamp, _state.Increment(i + ProviderPrunedCount, item)), i);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Refills only the bars the window and offset lag hold at <paramref name="restoreIndex"/>.
    /// </remarks>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        for (int p = FirstProviderAt(restoreIndex - OffsetPeriods - WindowPeriods + 1); p <= restoreIndex; p++)
        {
            _state.Advance(ProviderAt(p));
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ROLLING-PIVOTS({WindowPeriods},{OffsetPeriods},{PointType})");
}
