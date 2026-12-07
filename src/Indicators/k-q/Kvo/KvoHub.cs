namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the Klinger Volume Oscillator (KVO) indicator.
/// </summary>
public static partial class Kvo
{
    /// <summary>
    /// Creates a KVO streaming hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <returns>A KVO hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static KvoHub ToKvoHub(
        this IBarProvider<IBar> barProvider,
        int fastPeriods = 34,
        int slowPeriods = 55,
        int signalPeriods = 13)
        => new(barProvider, fastPeriods, slowPeriods, signalPeriods);
}

/// <summary>
/// Streaming hub for Klinger Volume Oscillator (KVO) calculations.
/// </summary>
public class KvoHub
    : ChainHub<IBar, KvoResult>, IKvo
{
    private readonly double _kFast;
    private readonly double _kSlow;
    private readonly double _kSignal;

    private KvoState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private KvoState _boundary;

    // recent state snapshots for O(1) near-tail rollback
    private readonly RollbackRing<KvoState> _rollback = new();

    private const byte SnapshotStateVersion = 3;

    internal KvoHub(
        IBarProvider<IBar> provider,
        int fastPeriods,
        int slowPeriods,
        int signalPeriods) : base(provider)
    {
        Kvo.Validate(fastPeriods, slowPeriods, signalPeriods);

        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;
        SignalPeriods = signalPeriods;

        _kFast = 2d / (fastPeriods + 1);
        _kSlow = 2d / (slowPeriods + 1);
        _kSignal = 2d / (signalPeriods + 1);

        Name = $"KVO({fastPeriods},{slowPeriods},{signalPeriods})";

        ValidateCacheSize(slowPeriods + signalPeriods + 1, Name);
        KeepPruneBoundary(signalPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int FastPeriods { get; }

    /// <inheritdoc/>
    public int SlowPeriods { get; }

    /// <inheritdoc/>
    public int SignalPeriods { get; }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            _boundary = _boundary.Increment(ProviderCache[p], FastPeriods, SlowPeriods, _kFast, _kSlow);
        }
    }

    /// <inheritdoc/>
    protected override (KvoResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        // the period count, not the cache index, gates each warmup, since a pruned cache stops growing
        int n = _state.Periods;
        _state = _state.Increment(item, FastPeriods, SlowPeriods, _kFast, _kSlow);
        _rollback.Add(item.Timestamp, _state);

        double? kvo = null;
        double? sig = null;

        if (n >= SlowPeriods + 1)
        {
            kvo = _state.PrevVfFastEma - _state.PrevVfSlowEma;

            if (n > SlowPeriods + SignalPeriods)
            {
                double prevSignal = ResultAt(i - 1).Signal ?? 0;
                sig = (kvo * _kSignal) + (prevSignal * (1 - _kSignal));
            }
            else if (n == SlowPeriods + SignalPeriods)
            {
                // current value first, then the earlier ones: Series' order, so the sum rounds the same
                double sum = kvo ?? 0;
                for (int p = i - SignalPeriods + 1; p < i; p++)
                {
                    sum += ResultAt(p).Oscillator ?? 0;
                }

                sig = sum / SignalPeriods;
            }
        }

        KvoResult r = new(
            Timestamp: item.Timestamp,
            Oscillator: kvo,
            Signal: sig);

        return (r, i);
    }

    /// <summary>
    /// Restore rolling state up to the specified index for accurate rebuilds.
    /// </summary>
    /// <param name="restoreIndex">Last ProviderCache index to preserve, or -1 to reset.</param>
    protected override void RollbackState(int restoreIndex)
    {
        _state = _boundary;

        if (restoreIndex < 0)
        {
            return;
        }

        // O(1) fast path: restore the exact state snapshot recorded when the
        // restore-point item was processed (near-tail rollbacks, the common
        // case for live corrections and forming-bar updates)
        if (_rollback.TryGet(
            ProviderCache[restoreIndex].Timestamp,
            out KvoState snapshot))
        {
            _state = snapshot;
            return;
        }

        for (int i = 0; i <= restoreIndex; i++)
        {
            _state = _state.Increment(ProviderCache[i], FastPeriods, SlowPeriods, _kFast, _kSlow);
        }
    }

    /// <inheritdoc/>
    private protected override SnapshotStateKind SnapshotState => SnapshotStateKind.Encoded;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"KVO({FastPeriods},{SlowPeriods},{SignalPeriods})");

    /// <inheritdoc/>
    private protected override byte[] CaptureSnapshotState()
        => SnapshotCodec.Write(SnapshotStateVersion, w => {
            WriteState(w, _state);

            // the rollback ring travels with the state, so corrections right after
            // a restore take the same path they would have without one
            SnapshotCodec.WriteRing(w, _rollback, WriteState);

            // the state at the prune boundary, which a rollback to the cache head replays from
            WriteState(w, _boundary);
        });

    /// <inheritdoc/>
    private protected override void RestoreSnapshotState(ReadOnlySpan<byte> state)
    {
        KvoState current = default;
        KvoState boundary = default;
        List<(DateTime Timestamp, KvoState State)> ring = [];

        SnapshotCodec.Read(state, SnapshotStateVersion, r => {
            current = ReadState(r);
            ring = SnapshotCodec.ReadRing(r, _rollback.Capacity, ReadState);
            boundary = ReadState(r);
        });

        _state = current;
        _boundary = boundary;
        SnapshotCodec.LoadRing(_rollback, ring);
    }

    private static void WriteState(BinaryWriter w, KvoState s)
    {
        w.Write(s.PrevHlc);
        w.Write(s.PrevTrend);
        w.Write(s.PrevDm);
        w.Write(s.PrevCm);
        w.Write(s.PrevVfFastEma);
        w.Write(s.PrevVfSlowEma);
        w.Write(s.SumVf);
        w.Write(s.Periods);
    }

    private static KvoState ReadState(BinaryReader r)
        => new(
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadInt32());
}
