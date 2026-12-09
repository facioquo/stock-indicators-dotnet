namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for creating CMF stream hubs.
/// </summary>
public class CmfHub : ChainHub<IBar, CmfResult>, ICmf
{
    private readonly CmfState _state;

    internal CmfHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods)
        : base(provider)
    {
        Cmf.Validate(lookbackPeriods);

        LookbackPeriods = lookbackPeriods;
        _state = new CmfState(lookbackPeriods);
        Name = $"CMF({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(Math.Max(1, lookbackPeriods - 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public override string ToString() => Cache.Count == 0 ? Name : $"{Name}({Cache[0].Timestamp:d})";

    /// <inheritdoc/>
    protected override (CmfResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        // refilled from the provider each time, so rollbacks need no state restore
        _state.Reset();

        for (int p = FirstProviderAt(i + 1 - LookbackPeriods); p < i; p++)
        {
            _ = _state.Push(ProviderAt(p));
        }

        return (_state.Increment(item), i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"CMF({LookbackPeriods})");
}

public static partial class Cmf
{
    /// <summary>
    /// Converts the bar provider to a CMF hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A CMF hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static CmfHub ToCmfHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 20)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new(barProvider, lookbackPeriods);
    }
}
