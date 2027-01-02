namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Money Flow Index (MFI).
/// </summary>
public class MfiHub : ChainHub<IBar, MfiResult>, IMfi
{
    private readonly MfiState _state;

    internal MfiHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods)
        : base(provider)
    {
        Mfi.Validate(lookbackPeriods);

        LookbackPeriods = lookbackPeriods;
        _state = new MfiState(lookbackPeriods);
        Name = $"MFI({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (MfiResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double mfi = _state.Increment(i + ProviderPrunedCount, item);

        MfiResult r = new(
            Timestamp: item.Timestamp,
            Mfi: mfi.NaN2Null());

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        for (int p = restoreIndex + 1 - LookbackPeriods; p <= restoreIndex; p++)
        {
            if (HasProviderAt(p))
            {
                _state.Push(ProviderAt(p));
            }
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"MFI({LookbackPeriods})");

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;
}

public static partial class Mfi
{
    /// <summary>
    /// Converts the bar provider to an MFI hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Number of lookback periods. Default is 14.</param>
    /// <returns>An MFI hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static MfiHub ToMfiHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 14)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new(barProvider, lookbackPeriods);
    }
}
