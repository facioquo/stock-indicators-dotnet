namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a Standard deviation stream hub.
/// </summary>
public class StdDevHub
    : ChainHub<IReusable, StdDevResult>, IStdDev
{
    private readonly RollingWindow<double> _window;

    internal StdDevHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        StdDev.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _window = new RollingWindow<double>(lookbackPeriods);
        Name = $"STDDEV({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (StdDevResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        StdDevResult r = StdDev.Increment(_window, LookbackPeriods, item.Timestamp, item.Value);

        return (r, i);
    }

    /// <summary>
    /// Restores the buffer state up to the specified timestamp.
    /// </summary>
    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _window.Clear();

        for (int p = FirstProviderAt(restoreIndex + 1 - LookbackPeriods); p <= restoreIndex; p++)
        {
            _window.Add(ProviderAt(p).Value);
        }
    }

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"STDDEV({LookbackPeriods})");
}

public static partial class StdDev
{
    /// <summary>
    /// Converts the chain provider to a StdDev hub.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A StdDev hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static StdDevHub ToStdDevHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
             => new(chainProvider, lookbackPeriods);
}
