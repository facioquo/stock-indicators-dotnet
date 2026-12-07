namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the SuperTrend using a stream hub.
/// </summary>
public class SuperTrendHub
    : StreamHub<IBar, SuperTrendResult>, ISuperTrend
{
    private const byte SnapshotStateVersion = 2;

    private readonly SuperTrendState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly SuperTrendState _boundary;

    // recent state snapshots for O(1) near-tail rollback
    private readonly RollbackRing<(bool IsBullish, double UpperBand, double LowerBand, double PrevAtr)> _rollback = new();

    internal SuperTrendHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods,
        double multiplier) : base(provider)
    {
        SuperTrend.Validate(lookbackPeriods, multiplier);

        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;
        _state = new SuperTrendState(multiplier);
        _boundary = new SuperTrendState(multiplier);
        Name = $"SUPERTREND({lookbackPeriods},{multiplier})";

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double Multiplier { get; }

    /// <inheritdoc/>
    protected override (SuperTrendResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (i + ProviderPrunedCount < LookbackPeriods)
        {
            return (new SuperTrendResult(item.Timestamp, null, null, null), i);
        }

        SuperTrendResult r = Increment(_state, i);

        _rollback.Add(item.Timestamp, _state.Capture());

        return (r, i);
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
            out (bool IsBullish, double UpperBand, double LowerBand, double PrevAtr) snapshot))
        {
            _state.Restore(snapshot);
            return;
        }

        for (int i = FirstCalculable(); i <= restoreIndex; i++)
        {
            Advance(_state, i);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int i = FirstCalculable(); i < providerCount; i++)
        {
            Advance(_boundary, i);
        }
    }

    // first cache index past the warmup
    private int FirstCalculable()
        => (int)Math.Max(0, LookbackPeriods - ProviderPrunedCount);

    private SuperTrendResult Increment(SuperTrendState state, int i)
    {
        IBar bar = ProviderAt(i);
        return state.Increment(
            bar.Timestamp,
            (double)bar.High,
            (double)bar.Low,
            (double)bar.Close,
            (double)ProviderAt(i - 1).Close,
            Atr.Increment(LookbackPeriods, ProviderHistory, ProviderHistoryIndex(i), state.PrevAtr));
    }

    // replays build no result, so they allocate nothing per bar
    private void Advance(SuperTrendState state, int i)
    {
        IBar bar = ProviderAt(i);
        state.Advance(
            (double)bar.High,
            (double)bar.Low,
            (double)bar.Close,
            (double)ProviderAt(i - 1).Close,
            Atr.Increment(LookbackPeriods, ProviderHistory, ProviderHistoryIndex(i), state.PrevAtr));
    }

    /// <inheritdoc/>
    private protected override SnapshotStateKind SnapshotState => SnapshotStateKind.Encoded;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"SUPERTREND({LookbackPeriods},{Multiplier})");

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
        (bool, double, double, double) current = default;
        (bool, double, double, double) boundary = default;
        List<(DateTime Timestamp, (bool IsBullish, double UpperBand, double LowerBand, double PrevAtr) State)> ring = [];

        SnapshotCodec.Read(state, SnapshotStateVersion, r => {
            current = ReadState(r);
            ring = SnapshotCodec.ReadRing(r, _rollback.Capacity, ReadState);
            boundary = ReadState(r);
        });

        _state.Restore(current);
        _boundary.Restore(boundary);
        SnapshotCodec.LoadRing(_rollback, ring);
    }

    private static void WriteState(
        BinaryWriter w, (bool IsBullish, double UpperBand, double LowerBand, double PrevAtr) s)
    {
        w.Write(s.IsBullish);
        w.Write(s.UpperBand);
        w.Write(s.LowerBand);
        w.Write(s.PrevAtr);
    }

    private static (bool IsBullish, double UpperBand, double LowerBand, double PrevAtr) ReadState(BinaryReader r)
        => (r.ReadBoolean(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
}

public static partial class SuperTrend
{
    /// <summary>
    /// Creates a SuperTrend hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Number of lookback periods.</param>
    /// <param name="multiplier">ATR multiplier used for band calculation.</param>
    /// <returns>An instance of <see cref="SuperTrendHub"/>.</returns>
    public static SuperTrendHub ToSuperTrendHub(
       this IBarProvider<IBar> barProvider,
       int lookbackPeriods = 10,
       double multiplier = 3)
           => new(barProvider, lookbackPeriods, multiplier);
}
