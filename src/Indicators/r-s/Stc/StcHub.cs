namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for creating Schaff Trend Cycle (STC) streaming hubs.
/// </summary>
public class StcHub
    : ChainHub<MacdResult, StcResult>, IStc
{
    private readonly StcState _state;
    private readonly StcState _boundaryState;

    // recent raw %K values for O(1) near-tail rollback
    private readonly RollbackRing<(double Older, double Prior, double Newest)> _rollback = new();

    internal StcHub(
        IChainProvider<IReusable> provider,
        int cyclePeriods,
        int fastPeriods,
        int slowPeriods)
        : this(
            provider.ToMacdHub(fastPeriods, slowPeriods, 1),
            cyclePeriods)
        => OwnProvider();

    internal StcHub(
        MacdHub macdHub,
        int cyclePeriods)
        : base(macdHub)
    {
        ArgumentNullException.ThrowIfNull(macdHub);
        Stc.Validate(cyclePeriods, macdHub.FastPeriods, macdHub.SlowPeriods);

        CyclePeriods = cyclePeriods;
        FastPeriods = macdHub.FastPeriods;
        SlowPeriods = macdHub.SlowPeriods;

        _state = new StcState(cyclePeriods);
        _boundaryState = new StcState(cyclePeriods);

        Name = $"STC({cyclePeriods},{FastPeriods},{SlowPeriods})";

        int requiredWarmup = Math.Max(FastPeriods, SlowPeriods) + cyclePeriods + 1;
        ValidateCacheSize(requiredWarmup, Name);
        KeepPruneBoundary(cyclePeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int CyclePeriods { get; }

    /// <inheritdoc/>
    public int FastPeriods { get; }

    /// <inheritdoc/>
    public int SlowPeriods { get; }

    /// <inheritdoc/>
    protected override (StcResult result, int index)
        ToIndicator(MacdResult item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double stc = _state.Increment(item.Macd.Null2NaN());
        _rollback.Add(item.Timestamp, _state.RawK);

        StcResult result = new(
            Timestamp: item.Timestamp,
            Stc: stc.NaN2Null());

        return (result, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        if (restoreIndex >= 0
            && _rollback.TryGet(ProviderCache[restoreIndex].Timestamp, out (double, double, double) rawK))
        {
            Restore(_state, rawK, restoreIndex);
            return;
        }

        // a raw %K can repeat from any distance back, so replay from the prune boundary
        Restore(_state, _boundaryState.RawK, -1);
        Replay(_state, restoreIndex + 1);
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        Restore(_boundaryState, _boundaryState.RawK, -1);
        Replay(_boundaryState, providerCount);
    }

    /// <summary>
    /// Sets a state to where it was after the period at an index.
    /// </summary>
    /// <param name="state">State to set.</param>
    /// <param name="rawK">Newest three raw %K values at that period.</param>
    /// <param name="index">Provider index of the period, or -1 for the prune boundary.</param>
    private void Restore(StcState state, (double Older, double Prior, double Newest) rawK, int index)
    {
        state.Reset(rawK);

        for (int p = FirstProviderAt(index + 1 - CyclePeriods); p <= index; p++)
        {
            state.AddMacd(ProviderAt(p).Macd.Null2NaN());
        }
    }

    private void Replay(StcState state, int count)
    {
        for (int p = 0; p < count; p++)
        {
            _ = state.Increment(ProviderCache[p].Macd.Null2NaN());
        }
    }

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;

    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
    {
        (double older, double prior, double newest) = _boundaryState.RawK;
        writer.Write(older);
        writer.Write(prior);
        writer.Write(newest);
    }

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
    {
        (double, double, double) rawK = (reader.ReadDouble(), reader.ReadDouble(), reader.ReadDouble());
        return () => _boundaryState.Reset(rawK);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"STC({CyclePeriods},{FastPeriods},{SlowPeriods})");
}

public static partial class Stc
{
    /// <summary>
    /// Creates a Schaff Trend Cycle (STC) streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="cyclePeriods">Number of periods for the cycle. Default is 10.</param>
    /// <param name="fastPeriods">Number of fast periods for the MACD calculation. Default is 23.</param>
    /// <param name="slowPeriods">Number of slow periods for the MACD calculation. Default is 50.</param>
    /// <returns>A STC hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static StcHub ToStcHub(
        this IChainProvider<IReusable> chainProvider,
        int cyclePeriods = 10,
        int fastPeriods = 23,
        int slowPeriods = 50)
    {
        // validate before the inner hub subscribes, so a bad argument cannot strand it
        Validate(cyclePeriods, fastPeriods, slowPeriods);
        return new(chainProvider, cyclePeriods, fastPeriods, slowPeriods);
    }

    /// <summary>
    /// Creates a new STC hub, using values from an existing MACD hub.
    /// </summary>
    /// <param name="macdHub">MACD hub.</param>
    /// <param name="cyclePeriods">Number of periods for the cycle. Default is 10.</param>
    /// <returns>An STC hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the MACD hub is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when cyclePeriods is invalid.</exception>
    /// <remarks>
    /// <para>IMPORTANT: This is not a normal chaining approach.</para>
    /// This extension overrides and enables a chain that specifically
    /// reuses the existing <see cref="MacdHub"/> in its internal construction.
    ///</remarks>
    public static StcHub ToStcHub(
        this MacdHub macdHub,
        int cyclePeriods = 10)
        => new(macdHub, cyclePeriods);
}
