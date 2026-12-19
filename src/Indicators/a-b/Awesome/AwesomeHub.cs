namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Awesome Oscillator.
/// </summary>
public class AwesomeHub
    : ChainHub<IReusable, AwesomeResult>, IAwesome
{
    private readonly RollingWindow<double> _window;

    internal AwesomeHub(
        IChainProvider<IReusable> provider,
        int fastPeriods,
        int slowPeriods) : base(provider)
    {
        Awesome.Validate(fastPeriods, slowPeriods);
        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;
        Name = $"AWESOME({fastPeriods},{slowPeriods})";
        _window = new RollingWindow<double>(slowPeriods);

        ValidateCacheSize(slowPeriods, Name);
        KeepPruneBoundary(slowPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int FastPeriods { get; }

    /// <inheritdoc/>
    public int SlowPeriods { get; }

    /// <inheritdoc/>
    protected override (AwesomeResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        AwesomeResult r = Awesome.Increment(
            _window, FastPeriods, SlowPeriods, item.Timestamp, item.Hl2OrValue());

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _window.Clear();

        for (int p = FirstProviderAt(restoreIndex + 1 - SlowPeriods); p <= restoreIndex; p++)
        {
            _window.Add(ProviderAt(p).Hl2OrValue());
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"AWESOME({FastPeriods},{SlowPeriods})");
}

public static partial class Awesome
{
    /// <summary>
    /// Creates an Awesome Oscillator hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="fastPeriods">Number of periods for the fast moving average. Default is 5.</param>
    /// <param name="slowPeriods">Number of periods for the slow moving average. Default is 34.</param>
    /// <returns>An Awesome Oscillator hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the periods are invalid.</exception>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static AwesomeHub ToAwesomeHub(
        this IChainProvider<IReusable> chainProvider,
        int fastPeriods = 5,
        int slowPeriods = 34)
        => new(chainProvider, fastPeriods, slowPeriods);
}
