namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for generating Renko chart series in a streaming manner.
/// </summary>
public class RenkoHub
    : BarProvider<IBar, RenkoResult>, IRenko
{
    private readonly RenkoState _state;

    // state after the provider bars pruned so far; a rollback replays from it
    private readonly RenkoState _boundary;
    private readonly List<RenkoResult> _bricks = [];

    internal RenkoHub(
        IBarProvider<IBar> provider,
        decimal brickSize,
        EndType endType) : base(provider)
    {
        Renko.Validate(brickSize);
        BrickSize = brickSize;
        EndType = endType;
        Name = $"RENKO({brickSize},{endType.ToString().ToUpperInvariant()})";
        _state = new RenkoState(brickSize, endType);
        _boundary = new RenkoState(brickSize, endType);

        ValidateCacheSize(2, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Renko is a transformation hub that doesn't have 1:1 timestamp alignment with input bars.
    /// Bricks are only created when price moves by brickSize, so not every bar produces a brick.
    /// Provider-driven pruning would incorrectly remove bricks, so Renko opts out.
    /// </remarks>
    protected override bool ShouldPruneOnProviderPrune => false;

    /// <summary>
    /// Renko hub settings. Since it can produce 0 or many bricks per bar,
    /// the default 1:1 in/out is not used and must be skipped to prevent
    /// same-date triggered rebuilds when caching.
    /// </summary>
    public override BinarySettings Properties { get; init; } = new(0b00000010);  // custom

    // a bar can complete several bricks
    /// <inheritdoc/>
    private protected override bool SharesTimestamps => true;

    /// <inheritdoc/>
    public decimal BrickSize { get; }

    /// <inheritdoc/>
    public EndType EndType { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// Builds zero to many bricks per bar. Sequential bricks can share a timestamp, so they
    /// bypass the duplicate check that <see cref="Properties"/> disables.
    /// </remarks>
    public override void OnAdd(IBar item, bool notify, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (CacheLock)
        {
            _state.Increment(item, _bricks);

            for (int b = 0; b < _bricks.Count; b++)
            {
                // a rebuild also replays the bars of bricks this hub has pruned
                if (!(_bricks[b].Timestamp <= PrunedThrough))
                {
                    AppendCache(_bricks[b], notify);
                }
            }

            _bricks.Clear();
        }
    }

    /// <inheritdoc />
    protected override (RenkoResult result, int index)
        ToIndicator(IBar item, int? indexHint)
        => throw new InvalidOperationException(); // not used

    /// <inheritdoc/>
    /// <remarks>
    /// Restarts from the last brick at or before <paramref name="restoreIndex"/> and replays
    /// the bars after it, which complete no brick. When bars can share a timestamp, a brick does
    /// not tell which of them completed it, so the replay starts at the prune boundary.
    /// </remarks>
    protected override void RollbackState(int restoreIndex)
    {
        _state.CopyFrom(_boundary);

        if (restoreIndex < 0)
        {
            return;
        }

        DateTime preserveTimestamp = ProviderCache[restoreIndex].Timestamp;
        RenkoResult? brick = ProviderSharesTimestamps
            ? null
            : Cache.LastOrDefault(c => c.Timestamp <= preserveTimestamp);
        int brickIndex = brick is null ? -1 : ProviderCache.IndexOf(brick.Timestamp, false);
        int start = 0;

        // a brick from a pruned bar is already in the boundary state, with the bars after it
        if (brick is not null && brickIndex >= 0)
        {
            _state.Restore(brick);
            start = brickIndex + 1;
        }

        for (int p = start; p <= restoreIndex; p++)
        {
            _state.Increment(ProviderCache[p], _bricks);
        }

        _bricks.Clear();
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            _boundary.Increment(ProviderCache[p], _bricks);
        }

        _bricks.Clear();
    }

    // the brick in progress at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => _boundary.Write(writer);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
        => _boundary.Read(reader);

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"RENKO({BrickSize},{EndType})");
}

public static partial class Renko
{
    /// <summary>
    /// Converts a bar provider to a Renko hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="brickSize">Size of each Renko brick.</param>
    /// <param name="endType">Price candle end type to use as the brick threshold.</param>
    /// <returns>A Renko hub.</returns>
    public static RenkoHub ToRenkoHub(
        this IBarProvider<IBar> barProvider,
        decimal brickSize,
        EndType endType = EndType.Close)
        => new(barProvider, brickSize, endType);
}
