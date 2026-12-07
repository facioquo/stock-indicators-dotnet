namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Chande Momentum Oscillator (CMO) calculations.
/// </summary>
public class CmoHub
    : ChainHub<IReusable, CmoResult>, ICmo
{
    private readonly Queue<double> _changes;

    internal CmoHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Cmo.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"CMO({lookbackPeriods})";
        _changes = new Queue<double>(lookbackPeriods);

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods + 1);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (CmoResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double cmo = HasProviderAt(i - 1)
            ? Cmo.Increment(_changes, LookbackPeriods, item.Value - ProviderAt(i - 1).Value)
            : double.NaN;

        return (new CmoResult(item.Timestamp, cmo.NaN2Null()), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _changes.Clear();

        for (int p = restoreIndex + 1 - LookbackPeriods; p <= restoreIndex; p++)
        {
            if (HasProviderAt(p - 1))
            {
                _changes.Update(LookbackPeriods, ProviderAt(p).Value - ProviderAt(p - 1).Value);
            }
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"CMO({LookbackPeriods})");
}

public static partial class Cmo
{
    /// <summary>
    /// Creates a CMO streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A CMO hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static CmoHub ToCmoHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
        => new(chainProvider, lookbackPeriods);
}
