namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Balance of Power (BOP).
/// </summary>
public class BopHub
    : ChainHub<IBar, BopResult>, IBop
{
    internal BopHub(
        IBarProvider<IBar> provider,
        int smoothPeriods) : base(provider)
    {
        Bop.Validate(smoothPeriods);
        SmoothPeriods = smoothPeriods;
        Name = $"BOP({smoothPeriods})";

        ValidateCacheSize(smoothPeriods, Name);
        KeepPruneBoundary(Math.Max(1, smoothPeriods - 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int SmoothPeriods { get; }

    /// <inheritdoc/>
    protected override (BopResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double bop = double.NaN;

        if (i + ProviderPrunedCount >= SmoothPeriods - 1)
        {
            double sum = 0;

            for (int p = i + 1 - SmoothPeriods; p <= i; p++)
            {
                IBar bar = ProviderAt(p);
                sum += Bop.Raw((double)bar.Open, (double)bar.High, (double)bar.Low, (double)bar.Close);
            }

            bop = sum / SmoothPeriods;
        }

        BopResult r = new(
            Timestamp: item.Timestamp,
            Bop: bop.NaN2Null());

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"BOP({SmoothPeriods})");
}

public static partial class Bop
{
    /// <summary>
    /// Creates a Balance of Power hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="smoothPeriods">Number of periods for smoothing. Default is 14.</param>
    /// <returns>A Balance of Power hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the smooth periods are invalid.</exception>
    public static BopHub ToBopHub(
        this IBarProvider<IBar> chainProvider,
        int smoothPeriods = 14)
        => new(chainProvider, smoothPeriods);
}
