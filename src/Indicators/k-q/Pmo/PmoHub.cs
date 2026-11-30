namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Price Momentum Oscillator (PMO).
/// </summary>
public class PmoHub
    : ChainHub<IReusable, PmoResult>, IPmo
{
    private readonly PmoState _state;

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

        Name = $"PMO({timePeriods},{smoothPeriods},{signalPeriods})";

        // first signal is at index timePeriods + smoothPeriods + signalPeriods - 2
        int requiredWarmup = timePeriods + smoothPeriods + signalPeriods - 1;
        ValidateCacheSize(requiredWarmup, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int TimePeriods { get; init; }

    /// <inheritdoc/>
    public int SmoothPeriods { get; init; }

    /// <inheritdoc/>
    public int SignalPeriods { get; init; }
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
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        for (int i = 0; i <= restoreIndex; i++)
        {
            _ = _state.Increment(ProviderCache[i].Value);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The state holds only bounded windows, so there is nothing to prune.</remarks>
    protected override void PruneState(DateTime toTimestamp)
    {
    }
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
