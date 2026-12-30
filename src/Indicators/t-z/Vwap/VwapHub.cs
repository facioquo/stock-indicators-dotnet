namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Volume Weighted Average Price (VWAP).
/// </summary>
public class VwapHub : ChainHub<IBar, VwapResult>
{
    private readonly bool _autoAnchor;
    private readonly Queue<(DateTime Timestamp, double Volume, double VolumeTp)> _stateQueue = new();
    private double _cumVolume;
    private double _cumVolumeTp;
    private double _prunedVolume;
    private double _prunedVolumeTp;
    private DateTime? _autoAnchorDate;

    internal VwapHub(
        IBarProvider<IBar> provider,
        DateTime? startDate = null)
        : base(provider)
    {
        StartDate = startDate;
        _autoAnchor = (startDate ?? default) == default;
        Name = "VWAP";
        ValidateCacheSize(1, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public DateTime? StartDate { get; private set; }

    /// <inheritdoc/>
    protected override (VwapResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double? vwap = Accumulate(item) && _cumVolume != 0
            ? _cumVolumeTp / _cumVolume
            : null;

        VwapResult r = new(
            Timestamp: item.Timestamp,
            Vwap: vwap);

        return (r, i);
    }

    /// <summary>
    /// Restores the cumulative state up to the specified timestamp.
    /// </summary>
    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _cumVolume = _prunedVolume;
        _cumVolumeTp = _prunedVolumeTp;
        _stateQueue.Clear();

        // an unpruned auto anchor follows the earliest bar, which a late arrival can change
        if (_autoAnchor)
        {
            if (PrunedThrough is null)
            {
                _autoAnchorDate = null;
            }

            StartDate = _autoAnchorDate;
        }

        for (int p = 0; p <= restoreIndex; p++)
        {
            _ = Accumulate(ProviderCache[p]);
        }
    }

    // adds the bar to the running sums; false when it is before the anchor
    private bool Accumulate(IBar bar)
    {
        if (StartDate == null)
        {
            StartDate = bar.Timestamp;
            _autoAnchorDate ??= StartDate;
        }

        if (bar.Timestamp < StartDate.Value)
        {
            return false;
        }

        double volume = (double)bar.Volume;
        double volumeTp = volume * ((double)bar.High + (double)bar.Low + (double)bar.Close) / 3;

        _cumVolume += volume;
        _cumVolumeTp += volumeTp;
        _stateQueue.Enqueue((bar.Timestamp, volume, volumeTp));

        return true;
    }

    /// <inheritdoc/>
    protected override void PruneState(DateTime toTimestamp)
    {
        while (_stateQueue.Count > 0 && _stateQueue.Peek().Timestamp <= toTimestamp)
        {
            (DateTime _, double volume, double volumeTp) = _stateQueue.Dequeue();
            _prunedVolume += volume;
            _prunedVolumeTp += volumeTp;
        }
    }

    // the totals pruned so far and the anchor they started from, which the rebuild after a restore resumes from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
    {
        writer.Write(_prunedVolume);
        writer.Write(_prunedVolumeTp);
        writer.Write(_autoAnchorDate is not null);
        writer.Write(_autoAnchorDate is DateTime anchor ? SnapshotCodec.ToStored(anchor) : 0L);
    }

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
    {
        double prunedVolume = reader.ReadDouble();
        double prunedVolumeTp = reader.ReadDouble();
        bool hasAnchor = SnapshotCodec.ReadFlag(reader);
        long stored = reader.ReadInt64();
        DateTime? anchor = hasAnchor ? SnapshotCodec.FromStored(stored) : null;

        return () => {
            _prunedVolume = prunedVolume;
            _prunedVolumeTp = prunedVolumeTp;
            _autoAnchorDate = anchor;
        };
    }

    // an auto-anchored hub follows its earliest bar, so only a fixed start date configures it
    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => _autoAnchor || StartDate is not { } start
            ? "VWAP"
            : string.Create(CultureInfo.InvariantCulture, $"VWAP({start.Ticks})");

    /// <inheritdoc/>
    public override string ToString() =>
        StartDate.HasValue ? $"VWAP({StartDate.Value:d})" : "VWAP";
}

/// <summary>
/// Provides extension methods for creating VWAP hubs.
/// </summary>
public static partial class Vwap
{
    /// <summary>
    /// Creates a VWAP streaming hub from a bars provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="startDate">Start date for VWAP calculation. If null, auto-anchors to first bar.</param>
    /// <returns>A VWAP streaming hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    public static VwapHub ToVwapHub(
        this IBarProvider<IBar> barProvider,
        DateTime? startDate = null)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new VwapHub(barProvider, startDate);
    }
}
