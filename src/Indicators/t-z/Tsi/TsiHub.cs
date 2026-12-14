namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the True Strength Index (TSI) indicator.
/// </summary>
public class TsiHub
    : ChainHub<IReusable, TsiResult>, ITsi
{
    private readonly TsiState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly TsiState _boundary;

    internal TsiHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods,
        int smoothPeriods,
        int signalPeriods) : base(provider)
    {
        Tsi.Validate(lookbackPeriods, smoothPeriods, signalPeriods);
        LookbackPeriods = lookbackPeriods;
        SmoothPeriods = smoothPeriods;
        SignalPeriods = signalPeriods;

        _state = new TsiState(lookbackPeriods, smoothPeriods, signalPeriods);
        _boundary = new TsiState(lookbackPeriods, smoothPeriods, signalPeriods);

        Name = $"TSI({lookbackPeriods},{smoothPeriods},{signalPeriods})";

        // Validate cache size for warmup requirements
        // First valid TSI signal at lookbackPeriods + smoothPeriods + signalPeriods - 1
        // due to sequential EMA of EMA (cs1 then cs2) followed by signal EMA.
        int requiredWarmup = lookbackPeriods + smoothPeriods + signalPeriods - 1;
        ValidateCacheSize(requiredWarmup, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public int SmoothPeriods { get; }

    /// <inheritdoc/>
    public int SignalPeriods { get; }

    /// <inheritdoc/>
    protected override (TsiResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double tsi, double signal) = _state.Increment(i + ProviderPrunedCount, item.Value);

        TsiResult r = new(
            Timestamp: item.Timestamp,
            Tsi: tsi.NaN2Null(),
            Signal: signal.NaN2Null());

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            _ = _boundary.Increment(p + ProviderPrunedCount, ProviderCache[p].Value);
        }
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.CopyFrom(_boundary);

        for (int i = 0; i <= restoreIndex; i++)
        {
            _ = _state.Increment(i + ProviderPrunedCount, ProviderCache[i].Value);
        }
    }

    // the state at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => _boundary.Write(writer);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
        => _boundary.Read(reader);

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"TSI({LookbackPeriods},{SmoothPeriods},{SignalPeriods})");
}

public static partial class Tsi
{
    /// <summary>
    /// Creates a TSI streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Number of periods for the lookback calculation.</param>
    /// <param name="smoothPeriods">Number of periods for the smoothing calculation.</param>
    /// <param name="signalPeriods">Number of periods for the signal calculation.</param>
    /// <returns>A TSI hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static TsiHub ToTsiHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 25,
        int smoothPeriods = 13,
        int signalPeriods = 7)
        => new(chainProvider, lookbackPeriods, smoothPeriods, signalPeriods);
}
