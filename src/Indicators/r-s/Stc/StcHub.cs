namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for creating Schaff Trend Cycle (STC) streaming hubs.
/// </summary>
public class StcHub
    : ChainHub<MacdResult, StcResult>, IStc
{
    private CircularDoubleBuffer _macdBuffer;
    private readonly Queue<double> _rawKBuffer;
    private int _sinceNaN = int.MaxValue; // periods since the latest NaN MACD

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

        _macdBuffer = new CircularDoubleBuffer(cyclePeriods);
        _rawKBuffer = new Queue<double>(3);

        Name = $"STC({cyclePeriods},{FastPeriods},{SlowPeriods})";

        int requiredWarmup = Math.Max(FastPeriods, SlowPeriods) + cyclePeriods + 1;
        ValidateCacheSize(requiredWarmup, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int CyclePeriods { get; init; }

    /// <inheritdoc/>
    public int FastPeriods { get; init; }

    /// <inheritdoc/>
    public int SlowPeriods { get; init; }

    /// <inheritdoc/>
    protected override (StcResult result, int index)
        ToIndicator(MacdResult item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        AddRawK(i, item.Macd.Null2NaN());

        double? stc = null;
        if (i >= SlowPeriods + CyclePeriods)
        {
            double sum = 0;
            foreach (double rawKValue in _rawKBuffer)
            {
                sum += rawKValue;
            }

            double smoothedK = sum / 3;
            stc = double.IsNaN(smoothedK) ? null : smoothedK;
        }

        StcResult result = new(
            Timestamp: item.Timestamp,
            Stc: stc);

        return (result, i);
    }

    /// <summary>
    /// Restores the stochastic state up to the specified timestamp.
    /// </summary>
    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _macdBuffer.Clear();
        _rawKBuffer.Clear();
        _sinceNaN = int.MaxValue;

        if (restoreIndex < 0)
        {
            return;
        }

        // replay enough periods to refill the MACD window behind the last three raw %K values
        int startIdx = Math.Max(0, restoreIndex - CyclePeriods - 2);
        for (int p = startIdx; p <= restoreIndex; p++)
        {
            AddRawK(p, ProviderCache[p].Macd.Null2NaN());
        }
    }

    /// <summary>
    /// Adds the raw %K of a MACD value to the smoothing window. A NaN MACD
    /// in the cycle window gives NaN, as in the static series.
    /// </summary>
    /// <param name="i">Index of the period in the provider cache.</param>
    /// <param name="macd">MACD value for the period, or NaN.</param>
    private void AddRawK(int i, double macd)
    {
        if (double.IsNaN(macd))
        {
            _sinceNaN = 0;
        }
        else
        {
            _macdBuffer.Add(macd);

            if (_sinceNaN < int.MaxValue)
            {
                _sinceNaN++;
            }
        }

        double rawK = i >= SlowPeriods + CyclePeriods - 2
            && _sinceNaN >= CyclePeriods
            && _macdBuffer.IsFull
            ? Stc.RawK(macd, _macdBuffer.GetMax(), _macdBuffer.GetMin())
            : double.NaN;

        _rawKBuffer.Enqueue(rawK);
        if (_rawKBuffer.Count > 3)
        {
            _ = _rawKBuffer.Dequeue();
        }
    }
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
        Stc.Validate(cyclePeriods, fastPeriods, slowPeriods);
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
