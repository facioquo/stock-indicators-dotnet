namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Pivot Points using a stream hub.
/// </summary>
public class PivotPointsHub
    : StreamHub<IBar, PivotPointsResult>
{
    private readonly PivotPointsState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly PivotPointsState _boundary;

    internal PivotPointsHub(
        IBarProvider<IBar> provider,
        BarInterval windowSize,
        PivotPointType pointType) : base(provider)
    {
        WindowSize = windowSize;
        PointType = pointType;
        Name = $"PIVOT-POINTS({windowSize},{pointType})";

        _state = new PivotPointsState(windowSize, pointType);
        _boundary = new PivotPointsState(windowSize, pointType);

        ValidateCacheSize(2, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public BarInterval WindowSize { get; }

    /// <inheritdoc/>
    public PivotPointType PointType { get; }

    /// <inheritdoc/>
    protected override (PivotPointsResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        return (PivotPoints.ToResult(item.Timestamp, _state.Increment(item)), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.CopyFrom(_boundary);

        for (int p = 0; p <= restoreIndex; p++)
        {
            _ = _state.Increment(ProviderCache[p]);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            _ = _boundary.Increment(ProviderCache[p]);
        }
    }

    // the window at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => _boundary.Write(writer);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
        => _boundary.Read(reader);

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"PIVOT-POINTS({WindowSize},{PointType})");
}

public static partial class PivotPoints
{
    /// <summary>
    /// Creates a PivotPoints streaming hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="windowSize">Size of the window for pivot calculation. Default is <see cref="BarInterval.Month"/>.</param>
    /// <param name="pointType">Type of pivot points to calculate. Default is <see cref="PivotPointType.Standard"/>.</param>
    /// <returns>An instance of <see cref="PivotPointsHub"/>.</returns>
    public static PivotPointsHub ToPivotPointsHub(
        this IBarProvider<IBar> barProvider,
        BarInterval windowSize = BarInterval.Month,
        PivotPointType pointType = PivotPointType.Standard)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new(barProvider, windowSize, pointType);
    }
}
