namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Average Directional Index (ADX).
/// </summary>
public class AdxHub
    : ChainHub<IBar, AdxResult>, IAdx
{
    private const byte SnapshotStateVersion = 3;

    private readonly AdxState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly AdxState _boundary;

    // recent state snapshots for O(1) near-tail rollback
    private readonly RollbackRing<AdxState.Snapshot> _rollback = new();

    internal AdxHub(
        IBarProvider<IBar> barProvider,
        int lookbackPeriods)
        : base(barProvider)
    {
        Adx.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _state = new AdxState(lookbackPeriods);
        _boundary = new AdxState(lookbackPeriods);
        Name = $"ADX({LookbackPeriods})";

        ValidateCacheSize(lookbackPeriods * 2, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public override string ToString() => Cache.Count > 0
        ? $"{Name}({Cache[0].Timestamp:d})"
        : Name;

    /// <inheritdoc/>
    protected override (AdxResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double Pdi, double Mdi, double Dx, double Adx)? step = _state.Increment(
            (double)item.High, (double)item.Low, (double)item.Close);

        _rollback.Add(item.Timestamp, _state.Capture());

        double priorAdx = i + ProviderPrunedCount >= LookbackPeriods
            ? ResultAt(i - LookbackPeriods).Adx.Null2NaN()
            : double.NaN;

        return (Adx.ToResult(item.Timestamp, step, priorAdx), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Restore(_boundary.Capture());

        if (restoreIndex < 0)
        {
            return;
        }

        // O(1) fast path: restore the snapshot recorded when the restore-point item was processed
        if (_rollback.TryGet(
            ProviderCache[restoreIndex].Timestamp,
            out AdxState.Snapshot snapshot))
        {
            _state.Restore(snapshot);
            return;
        }

        for (int i = 0; i <= restoreIndex; i++)
        {
            IBar bar = ProviderCache[i];
            _ = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int i = 0; i < providerCount; i++)
        {
            IBar bar = ProviderCache[i];
            _ = _boundary.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }

    /// <inheritdoc/>
    private protected override SnapshotStateKind SnapshotState => SnapshotStateKind.Encoded;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ADX({LookbackPeriods})");

    /// <inheritdoc/>
    private protected override byte[] CaptureSnapshotState()
        => SnapshotCodec.Write(SnapshotStateVersion, w => {
            WriteState(w, _state.Capture());

            // the rollback ring travels with the state, so corrections right after
            // a restore take the same path they would have without one
            SnapshotCodec.WriteRing(w, _rollback, WriteState);

            // the state at the prune boundary, which a rollback to the cache head replays from
            WriteState(w, _boundary.Capture());
        });

    /// <inheritdoc/>
    private protected override void RestoreSnapshotState(ReadOnlySpan<byte> state)
    {
        AdxState.Snapshot current = default;
        AdxState.Snapshot boundary = default;
        List<(DateTime Timestamp, AdxState.Snapshot State)> ring = [];

        SnapshotCodec.Read(state, SnapshotStateVersion, r => {
            current = ReadState(r);
            ring = SnapshotCodec.ReadRing(r, _rollback.Capacity, ReadState);
            boundary = ReadState(r);
        });

        _state.Restore(current);
        _boundary.Restore(boundary);
        SnapshotCodec.LoadRing(_rollback, ring);
    }

    private static void WriteState(BinaryWriter w, AdxState.Snapshot s)
    {
        w.Write(s.Periods);
        w.Write(s.IsFirstPeriod);
        w.Write(s.PrevHigh);
        w.Write(s.PrevLow);
        w.Write(s.PrevClose);
        w.Write(s.PrevTrs);
        w.Write(s.PrevPdm);
        w.Write(s.PrevMdm);
        w.Write(s.PrevAdx);
        w.Write(s.SumTr);
        w.Write(s.SumPdm);
        w.Write(s.SumMdm);
        w.Write(s.SumDx);
    }

    private static AdxState.Snapshot ReadState(BinaryReader r)
        => new(
            r.ReadInt32(),
            r.ReadBoolean(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble());
}

public static partial class Adx
{
    /// <summary>
    /// Creates a stream hub for ADX indicator calculations.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static AdxHub ToAdxHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 14)
             => new(barProvider, lookbackPeriods);
}
