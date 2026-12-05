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
    public double FastLimit { get; init; }

    /// <inheritdoc/>
    public double SlowLimit { get; init; }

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
        => _state.KeepFirst(restoreIndex + 1);

    /// <inheritdoc/>
    protected override void PruneState(DateTime toTimestamp)
        => _state.KeepLast(Cache.Count);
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
    public static MamaHub ToMamaHub(
        this IChainProvider<IReusable> chainProvider,
        double fastLimit = 0.5,
        double slowLimit = 0.05)
        => new(chainProvider, fastLimit, slowLimit);
}
