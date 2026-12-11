namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Choppiness Index (CHOP) on a series of bars.
/// </summary>
public class ChopHub
    : ChainHub<IBar, ChopResult>, IChop
{
    private readonly ChopState _state;

    internal ChopHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods) : base(provider)
    {
        Chop.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _state = new ChopState(lookbackPeriods);
        Name = $"CHOP({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods + 1);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (ChopResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        ChopResult r = new(
            Timestamp: item.Timestamp,
            Chop: _state.Increment((double)item.High, (double)item.Low, (double)item.Close));

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        // the window holds the last LookbackPeriods ranges, so it refills from the bar before them
        for (int p = FirstProviderAt(restoreIndex - LookbackPeriods); p <= restoreIndex; p++)
        {
            IBar bar = ProviderAt(p);
            _ = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"CHOP({LookbackPeriods})");
}

public static partial class Chop
{
    /// <summary>
    /// Creates a Choppiness Index (CHOP) streaming hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A ChopHub instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static ChopHub ToChopHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 14)
             => new(barProvider, lookbackPeriods);
}
