namespace FacioQuo.Stock.Indicators;

/// <inheritdoc />
public class TrHub
    : ChainHub<IBar, TrResult>
{
    internal TrHub(IBarProvider<IBar> provider)
        : base(provider)
    {
        Name = "TRUE RANGE";

        ValidateCacheSize(2, Name);
        KeepPruneBoundary(1);

        Reinitialize();
    }

    /// <inheritdoc/>
    protected override (TrResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        TrResult r = new(
            item.Timestamp,
            !HasProviderAt(i - 1) ? null : Tr.Increment((double)item.High, (double)item.Low, (double)ProviderAt(i - 1).Close));

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => "TR";
}

public static partial class Tr
{
    /// <summary>
    /// Converts a bar provider to a True Range (TR) hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <returns>A True Range (TR) hub.</returns>
    public static TrHub ToTrHub(
        this IBarProvider<IBar> barProvider)
             => new(barProvider);
}
