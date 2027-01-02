namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for ATR Trailing Stop using a stream hub.
/// </summary>
public class AtrStopHub
    : StreamHub<IBar, AtrStopResult>, IAtrStop
{
    private readonly AtrStopState _state;

    // bands after the provider items pruned so far; a rollback replays from them
    private readonly AtrStopState _boundary;

    // recent state snapshots for O(1) near-tail rollback
    private readonly RollbackRing<(bool IsBullish, double UpperBand, double LowerBand)> _rollback = new();

    internal AtrStopHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods,
        double multiplier,
        EndType endType) : base(provider)
    {
        AtrStop.Validate(lookbackPeriods, multiplier);

        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;
        EndType = endType;
        _state = new AtrStopState(multiplier, endType);
        _boundary = new AtrStopState(multiplier, endType);
        Name = $"ATR-STOP({lookbackPeriods},{multiplier},{endType.ToString().ToUpperInvariant()})";

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double Multiplier { get; }

    /// <inheritdoc/>
    public EndType EndType { get; }

    /// <inheritdoc/>
    protected override (AtrStopResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (i + ProviderPrunedCount < LookbackPeriods)
        {
            return (new AtrStopResult(item.Timestamp), i);
        }

        double prevAtr = ResultAt(i - 1).Atr.Null2NaN();
        double atr = Atr.Increment(LookbackPeriods, ProviderHistory, ProviderHistoryIndex(i), prevAtr);
        AtrStopResult r = Increment(_state, i, double.IsNaN(prevAtr), atr);

        _rollback.Add(item.Timestamp, _state.Capture());

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Restore(_boundary.Capture());

        if (restoreIndex < 0 || restoreIndex + ProviderPrunedCount < LookbackPeriods)
        {
            return;
        }

        // O(1) fast path: restore the snapshot recorded when the restore-point item was processed
        if (_rollback.TryGet(
            ProviderCache[restoreIndex].Timestamp,
            out (bool IsBullish, double UpperBand, double LowerBand) snapshot))
        {
            _state.Restore(snapshot);
            return;
        }

        // a result shows only the band of its trend, so replay both bands from the boundary
        for (int p = FirstCalculable(); p <= restoreIndex; p++)
        {
            Advance(_state, p, IsFirst(p), Cache[p].Atr.Null2NaN());
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = FirstCalculable(); p < providerCount; p++)
        {
            Advance(_boundary, p, IsFirst(p), Cache[p].Atr.Null2NaN());
        }
    }

    // first cache index past the warmup
    private int FirstCalculable()
        => (int)Math.Max(0, LookbackPeriods - ProviderPrunedCount);

    private bool IsFirst(int i)
        => !HasResultAt(i - 1) || ResultAt(i - 1).Atr is null;

    private AtrStopResult Increment(AtrStopState state, int i, bool isFirst, double atr)
    {
        IBar bar = ProviderAt(i);
        return state.Increment(
            isFirst, bar.Timestamp, (double)bar.High, (double)bar.Low, (double)bar.Close,
            (double)ProviderAt(i - 1).Close, atr);
    }

    // replays build no result, so they allocate nothing per bar
    private void Advance(AtrStopState state, int i, bool isFirst, double atr)
    {
        IBar bar = ProviderAt(i);
        state.Advance(
            isFirst, (double)bar.High, (double)bar.Low, (double)bar.Close,
            (double)ProviderAt(i - 1).Close, atr);
    }

    // the state at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
    {
        (bool isBullish, double upperBand, double lowerBand) = _boundary.Capture();
        writer.Write(isBullish);
        writer.Write(upperBand);
        writer.Write(lowerBand);
    }

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
    {
        (bool, double, double) boundary = (SnapshotCodec.ReadFlag(reader), reader.ReadDouble(), reader.ReadDouble());
        return () => _boundary.Restore(boundary);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ATR-STOP({LookbackPeriods},{Multiplier},{EndType})");

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;
}

public static partial class AtrStop
{
    /// <summary>
    /// Creates an ATR Stop hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Number of lookback periods.</param>
    /// <param name="multiplier">ATR multiplier.</param>
    /// <param name="endType">Price end type to use.</param>
    /// <returns>An instance of <see cref="AtrStopHub"/>.</returns>
    public static AtrStopHub ToAtrStopHub(
       this IBarProvider<IBar> barProvider,
       int lookbackPeriods = 21,
       double multiplier = 3,
       EndType endType = EndType.Close)
           => new(barProvider, lookbackPeriods, multiplier, endType);
}
