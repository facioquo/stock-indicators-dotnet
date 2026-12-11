namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for creating OBV hubs.
/// </summary>
public class ObvHub : ChainHub<IBar, ObvResult>
{
    internal ObvHub(
        IBarProvider<IBar> provider) : base(provider)
    {
        Name = "OBV";
        ValidateCacheSize(1, Name);
        KeepPruneBoundary(1);

        Reinitialize();
    }

    /// <inheritdoc/>
    protected override (ObvResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double prevClose = HasProviderAt(i - 1) ? (double)ProviderAt(i - 1).Close : double.NaN;
        double prevObv = HasResultAt(i - 1) ? ResultAt(i - 1).Value : 0;

        ObvResult r = Obv.Increment(
            item.Timestamp,
            (double)item.Close,
            (double)item.Volume,
            prevClose,
            prevObv);

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => "OBV";
}

public static partial class Obv
{
    /// <summary>
    /// Converts the bar provider to an OBV hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <returns>An OBV hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    public static ObvHub ToObvHub(
        this IBarProvider<IBar> barProvider)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new(barProvider);
    }
}
