namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Chaikin Oscillator.
/// </summary>
public class ChaikinOscHub
    : ChainHub<IBar, ChaikinOscResult>, IChaikinOsc
{
    private readonly ChaikinOscState _state;

    internal ChaikinOscHub(
        IBarProvider<IBar> provider,
        int fastPeriods,
        int slowPeriods) : base(provider)
    {
        ChaikinOsc.Validate(fastPeriods, slowPeriods);
        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;

        FastK = 2d / (fastPeriods + 1);
        SlowK = 2d / (slowPeriods + 1);

        _state = new ChaikinOscState(fastPeriods, slowPeriods);

        Name = $"CHAIKIN_OSC({fastPeriods},{slowPeriods})";

        ValidateCacheSize(slowPeriods, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int FastPeriods { get; init; }

    /// <inheritdoc/>
    public int SlowPeriods { get; init; }

    /// <inheritdoc/>
    public double FastK { get; private init; }

    /// <inheritdoc/>
    public double SlowK { get; private init; }

    /// <inheritdoc/>
    protected override (ChaikinOscResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        // rebuilt from cached results each time, so rollbacks need no state restore;
        // only the seed windows need more than the prior result
        _state.Reset();

        int start = i > 0 && Cache[i - 1].SlowEma is null
            ? Math.Max(0, i - SlowPeriods)
            : Math.Max(0, i - 1);

        for (int p = start; p < i; p++)
        {
            _state.Restore(Cache[p]);
        }

        return (_state.Increment(item), i);
    }
}

public static partial class ChaikinOsc
{
    /// <summary>
    /// Creates a Chaikin Oscillator hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA. Default is 3.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA. Default is 10.</param>
    /// <returns>A Chaikin Oscillator hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the periods are invalid.</exception>
    public static ChaikinOscHub ToChaikinOscHub(
        this IBarProvider<IBar> chainProvider,
        int fastPeriods = 3,
        int slowPeriods = 10)
        => new(chainProvider, fastPeriods, slowPeriods);
}
