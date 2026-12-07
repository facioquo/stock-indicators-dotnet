namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Parabolic SAR.
/// </summary>
public class ParabolicSarHub
    : ChainHub<IBar, ParabolicSarResult>, IParabolicSar
{
    private const byte SnapshotStateVersion = 1;

    private readonly ParabolicSarState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly ParabolicSarState _boundary;

    // recent state snapshots for O(1) near-tail rollback
    private readonly RollbackRing<ParabolicSarState.Snapshot> _rollback = new();

    internal ParabolicSarHub(
        IBarProvider<IBar> provider,
        double accelerationStep = 0.02,
        double maxAccelerationFactor = 0.2)
        : this(provider, accelerationStep, maxAccelerationFactor, accelerationStep)
    {
    }

    internal ParabolicSarHub(
        IBarProvider<IBar> provider,
        double accelerationStep,
        double maxAccelerationFactor,
        double initialFactor) : base(provider)
    {
        ParabolicSar.Validate(accelerationStep, maxAccelerationFactor, initialFactor);

        AccelerationStep = accelerationStep;
        MaxAccelerationFactor = maxAccelerationFactor;
        InitialFactor = initialFactor;
        _state = new ParabolicSarState(accelerationStep, maxAccelerationFactor, initialFactor);
        _boundary = new ParabolicSarState(accelerationStep, maxAccelerationFactor, initialFactor);
        Name = $"PSAR({accelerationStep},{maxAccelerationFactor},{initialFactor})";

        ValidateCacheSize(2, Name);
        KeepPruneBoundary(1);

        Reinitialize();
    }

    /// <inheritdoc/>
    public double AccelerationStep { get; }

    /// <inheritdoc/>
    public double MaxAccelerationFactor { get; }

    /// <inheritdoc/>
    public double InitialFactor { get; }

    /// <inheritdoc/>
    protected override (ParabolicSarResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double sar, bool? isReversal) = _state.Increment((double)item.High, (double)item.Low);

        _rollback.Add(item.Timestamp, _state.Capture());

        return (new ParabolicSarResult(item.Timestamp, sar.NaN2Null(), isReversal), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        if (restoreIndex < 0)
        {
            CopyBoundary();
            return;
        }

        // O(1) fast path: restore the snapshot recorded when the restore-point item was
        // processed, then the prior bars as sequential processing leaves them
        if (_rollback.TryGet(ProviderCache[restoreIndex].Timestamp, out ParabolicSarState.Snapshot snapshot))
        {
            _state.Restore(snapshot);

            for (int p = restoreIndex - 1; p <= restoreIndex; p++)
            {
                if (HasProviderAt(p))
                {
                    IBar prior = ProviderAt(p);
                    _state.PriorBars.Enqueue(((double)prior.High, (double)prior.Low));
                }
            }

            return;
        }

        CopyBoundary();

        for (int p = 0; p <= restoreIndex; p++)
        {
            IBar bar = ProviderCache[p];
            _ = _state.Increment((double)bar.High, (double)bar.Low);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            IBar bar = ProviderCache[p];
            _ = _boundary.Increment((double)bar.High, (double)bar.Low);
        }
    }

    private void CopyBoundary()
    {
        _state.Restore(_boundary.Capture());
        _state.PriorBars.CopyFrom(_boundary.PriorBars);
    }

    /// <inheritdoc/>
    private protected override SnapshotStateKind SnapshotState => SnapshotStateKind.Encoded;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"PSAR({AccelerationStep},{MaxAccelerationFactor},{InitialFactor})");

    /// <inheritdoc/>
    private protected override byte[] CaptureSnapshotState()
        => SnapshotCodec.Write(SnapshotStateVersion, w => {
            WriteState(w, _state.Capture());

            w.Write(_state.PriorBars.Count);

            foreach ((double high, double low) in _state.PriorBars)
            {
                w.Write(high);
                w.Write(low);
            }

            // the rollback ring travels with the state, so corrections right after
            // a restore take the same path they would have without one
            SnapshotCodec.WriteRing(w, _rollback, WriteState);
        });

    /// <inheritdoc/>
    private protected override void RestoreSnapshotState(ReadOnlySpan<byte> state)
    {
        ParabolicSarState.Snapshot current = default;
        (double High, double Low)[] buffer = [];
        List<(DateTime Timestamp, ParabolicSarState.Snapshot State)> ring = [];

        SnapshotCodec.Read(state, SnapshotStateVersion, r => {
            current = ReadState(r);

            int count = r.ReadInt32();

            if (count is < 0 or > 2)
            {
                throw new InvalidDataException($"Prior-bar count {count} is out of range.");
            }

            buffer = new (double High, double Low)[count];

            for (int i = 0; i < count; i++)
            {
                buffer[i] = (r.ReadDouble(), r.ReadDouble());
            }

            ring = SnapshotCodec.ReadRing(r, _rollback.Capacity, ReadState);
        });

        _state.Reset();
        _state.Restore(current);

        foreach ((double High, double Low) bar in buffer)
        {
            _state.PriorBars.Enqueue(bar);
        }

        SnapshotCodec.LoadRing(_rollback, ring);
    }

    private static void WriteState(BinaryWriter w, ParabolicSarState.Snapshot s)
    {
        w.Write(s.AccelerationFactor);
        w.Write(s.ExtremePoint);
        w.Write(s.PriorSar);
        w.Write(s.IsRising);
        w.Write(s.IsInitialized);
        w.Write(s.FirstReversalFound);
    }

    private static ParabolicSarState.Snapshot ReadState(BinaryReader r)
        => new(
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadDouble(),
            r.ReadBoolean(),
            r.ReadBoolean(),
            r.ReadBoolean());
}

public static partial class ParabolicSar
{
    /// <summary>
    /// Creates a Parabolic SAR streaming hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="accelerationStep">Acceleration step for the SAR calculation. Default is 0.02.</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor for the SAR calculation. Default is 0.2.</param>
    /// <returns>A Parabolic SAR hub.</returns>
    public static ParabolicSarHub ToParabolicSarHub(
        this IBarProvider<IBar> barProvider,
        double accelerationStep = 0.02,
        double maxAccelerationFactor = 0.2)
        => new(barProvider, accelerationStep, maxAccelerationFactor);

    /// <summary>
    /// Creates a Parabolic SAR streaming hub from a bar provider with custom initial factor.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="accelerationStep">Acceleration step for the SAR calculation.</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor for the SAR calculation.</param>
    /// <param name="initialFactor">Initial acceleration factor for the SAR calculation.</param>
    /// <returns>A Parabolic SAR hub.</returns>
    public static ParabolicSarHub ToParabolicSarHub(
        this IBarProvider<IBar> barProvider,
        double accelerationStep,
        double maxAccelerationFactor,
        double initialFactor)
        => new(barProvider, accelerationStep, maxAccelerationFactor, initialFactor);
}
