namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for MAMA.
/// </summary>
public class MamaHub
    : ChainHub<IReusable, MamaResult>, IMama
{
    private readonly MamaState _state;

    internal MamaHub(
        IChainProvider<IReusable> provider,
        double fastLimit,
        double slowLimit) : base(provider)
    {
        Mama.Validate(fastLimit, slowLimit);
        FastLimit = fastLimit;
        SlowLimit = slowLimit;
        _state = new MamaState(fastLimit, slowLimit);
        Name = $"MAMA({fastLimit},{slowLimit})";

        ValidateCacheSize(50, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public double FastLimit { get; }

    /// <inheritdoc/>
    public double SlowLimit { get; }

    /// <inheritdoc/>
    protected override (MamaResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double mama, double fama) = _state.Increment(item.Hl2OrValue());

        MamaResult result = new(
            Timestamp: item.Timestamp,
            Mama: mama.NaN2Null(),
            Fama: fama.NaN2Null());

        return (result, i);
    }

    /// <inheritdoc/>
    /// <remarks>The state holds one step per provider value, so truncation restores it.</remarks>
    protected override void RollbackState(int restoreIndex)

        // the state also holds the steps kept before the cache head
        => _state.KeepFirst(_state.Count - Cache.Count + restoreIndex + 1);

    // deepest step the state reads back from the current one
    private const int PrunedStepsKept = 6;

    /// <inheritdoc/>
    protected override void PruneState(DateTime toTimestamp)
        // keep the steps a rollback to the head reads back through
        => _state.KeepLast(Cache.Count + PrunedStepsKept);

    // the steps kept before the cache head, which the rebuild after a restore reads back through
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => _state.WriteFirst(writer, _state.Count - Cache.Count);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
        => _state.ReadFirst(reader, PrunedStepsKept);

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"MAMA({FastLimit},{SlowLimit})");
}

public static partial class Mama
{
    /// <summary>
    /// Creates a MAMA streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="fastLimit">Fast limit for the MAMA calculation.</param>
    /// <param name="slowLimit">Slow limit for the MAMA calculation.</param>
    /// <returns>A MAMA hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the limits are invalid.</exception>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static MamaHub ToMamaHub(
        this IChainProvider<IReusable> chainProvider,
        double fastLimit = 0.5,
        double slowLimit = 0.05)
        => new(chainProvider, fastLimit, slowLimit);
}
