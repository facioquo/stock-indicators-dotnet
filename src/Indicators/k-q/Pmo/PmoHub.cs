namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Price Momentum Oscillator (PMO).
/// </summary>
public class PmoHub
    : ChainHub<IReusable, PmoResult>, IPmo
{
    private readonly PmoState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly PmoState _boundary;

    internal PmoHub(
        IChainProvider<IReusable> provider,
        int timePeriods,
        int smoothPeriods,
        int signalPeriods) : base(provider)
    {
        Pmo.Validate(timePeriods, smoothPeriods, signalPeriods);
        TimePeriods = timePeriods;
        SmoothPeriods = smoothPeriods;
        SignalPeriods = signalPeriods;

        _state = new PmoState(timePeriods, smoothPeriods, signalPeriods);
        _boundary = new PmoState(timePeriods, smoothPeriods, signalPeriods);

        Name = $"PMO({timePeriods},{smoothPeriods},{signalPeriods})";

        // first signal is at index timePeriods + smoothPeriods + signalPeriods - 2
        int requiredWarmup = timePeriods + smoothPeriods + signalPeriods - 1;
        ValidateCacheSize(requiredWarmup, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int TimePeriods { get; }

    /// <inheritdoc/>
    public int SmoothPeriods { get; }

    /// <inheritdoc/>
    public int SignalPeriods { get; }

    /// <inheritdoc/>
    protected override (PmoResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double pmo, double signal) = _state.Increment(item.Value);

        PmoResult r = new(
            Timestamp: item.Timestamp,
            Pmo: pmo.NaN2Null(),
            Signal: signal.NaN2Null());

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            _ = _boundary.Increment(ProviderCache[p].Value);
        }
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.CopyFrom(_boundary);

        for (int i = 0; i <= restoreIndex; i++)
        {
            _ = _state.Increment(ProviderCache[i].Value);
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
        => string.Create(CultureInfo.InvariantCulture, $"PMO({TimePeriods},{SmoothPeriods},{SignalPeriods})");
}

public static partial class Pmo
{
    /// <summary>
    /// Creates a PMO streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="timePeriods">Number of periods for the time span.</param>
    /// <param name="smoothPeriods">Number of periods for smoothing.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <returns>A PMO hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static PmoHub ToPmoHub(
        this IChainProvider<IReusable> chainProvider,
        int timePeriods = 35,
        int smoothPeriods = 20,
        int signalPeriods = 10)
        => new(chainProvider, timePeriods, smoothPeriods, signalPeriods);
}
