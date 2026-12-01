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
            i == 0 ? null : Tr.Increment((double)item.High, (double)item.Low, (double)ProviderCache[i - 1].Close));

        return (r, i);
    }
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
