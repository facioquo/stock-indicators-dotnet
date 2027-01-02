namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Commodity Channel Index (CCI) calculations.
/// </summary>
public class CciHub
    : ChainHub<IBar, CciResult>, ICci
{
    private readonly RollingWindow<double> _window;

    internal CciHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods) : base(provider)
    {
        Cci.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"CCI({lookbackPeriods})";
        _window = new RollingWindow<double>(lookbackPeriods);

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (CciResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double cci = Cci.Increment(
            _window, LookbackPeriods, (double)item.High, (double)item.Low, (double)item.Close);

        return (new CciResult(item.Timestamp, cci.NaN2Null()), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _window.Clear();

        for (int p = FirstProviderAt(restoreIndex + 1 - LookbackPeriods); p <= restoreIndex; p++)
        {
            IBar bar = ProviderAt(p);
            _ = Cci.Increment(
                _window, LookbackPeriods, (double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 3;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"CCI({LookbackPeriods})");
}

public static partial class Cci
{
    /// <summary>
    /// Creates a CCI hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A CCI hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static CciHub ToCciHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 20)
        => new(barProvider, lookbackPeriods);
}
