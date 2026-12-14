namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for PVO (Percentage Volume Oscillator).
/// </summary>
public class PvoHub
    : ChainHub<IReusable, PvoResult>, IPvo
{
    private readonly PvoState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly PvoState _boundary;

    internal PvoHub(
        IChainProvider<IReusable> provider,
        int fastPeriods,
        int slowPeriods,
        int signalPeriods) : base(provider)
    {
        Pvo.Validate(fastPeriods, slowPeriods, signalPeriods);
        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;
        SignalPeriods = signalPeriods;

        FastK = 2d / (fastPeriods + 1);
        SlowK = 2d / (slowPeriods + 1);
        SignalK = 2d / (signalPeriods + 1);

        _state = new PvoState(fastPeriods, slowPeriods, signalPeriods);
        _boundary = new PvoState(fastPeriods, slowPeriods, signalPeriods);

        Name = $"PVO({fastPeriods},{slowPeriods},{signalPeriods})";

        int requiredWarmup = Math.Max(fastPeriods, slowPeriods) + signalPeriods;
        ValidateCacheSize(requiredWarmup, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int FastPeriods { get; }

    /// <inheritdoc/>
    public int SlowPeriods { get; }

    /// <inheritdoc/>
    public int SignalPeriods { get; }

    /// <inheritdoc/>
    public double FastK { get; }

    /// <inheritdoc/>
    public double SlowK { get; }

    /// <inheritdoc/>
    public double SignalK { get; }

    /// <inheritdoc/>
    protected override (PvoResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double pvo, double signal) = _state.Increment(item.Value);

        PvoResult r = new(
            Timestamp: item.Timestamp,
            Pvo: pvo.NaN2Null(),
            Signal: signal.NaN2Null(),
            Histogram: (pvo - signal).NaN2Null());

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
        => string.Create(CultureInfo.InvariantCulture, $"PVO({FastPeriods},{SlowPeriods},{SignalPeriods})");
}

public static partial class Pvo
{
    /// <summary>
    /// Creates a PVO streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA. Default is 12.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA. Default is 26.</param>
    /// <param name="signalPeriods">Number of periods for the signal line. Default is 9.</param>
    /// <returns>A PVO hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static PvoHub ToPvoHub(
        this IChainProvider<IReusable> chainProvider,
        int fastPeriods = 12,
        int slowPeriods = 26,
        int signalPeriods = 9)
        => new(chainProvider, fastPeriods, slowPeriods, signalPeriods);

    /// <summary>
    /// Creates a PVO streaming hub from a bar provider (extracts Volume).
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA. Default is 12.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA. Default is 26.</param>
    /// <param name="signalPeriods">Number of periods for the signal line. Default is 9.</param>
    /// <returns>A PVO hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static PvoHub ToPvoHub(
        this IBarProvider<IBar> barProvider,
        int fastPeriods = 12,
        int slowPeriods = 26,
        int signalPeriods = 9)
    {
        // validate before the inner hub subscribes, so a bad argument cannot strand it
        Validate(fastPeriods, slowPeriods, signalPeriods);

        PvoHub hub = barProvider
            .ToBarPartHub(CandlePart.Volume)
            .ToPvoHub(fastPeriods, slowPeriods, signalPeriods);

        hub.OwnProvider();
        return hub;
    }
}
