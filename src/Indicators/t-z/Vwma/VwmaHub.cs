namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for creating VWMA hubs.
/// </summary>
public class VwmaHub
    : ChainHub<IBar, VwmaResult>, IVwma
{
    internal VwmaHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods,
        CandlePart candlePart) : base(provider)
    {
        Vwma.Validate(lookbackPeriods, candlePart);
        LookbackPeriods = lookbackPeriods;
        CandlePart = candlePart;
        Name = candlePart == CandlePart.Close
            ? $"VWMA({lookbackPeriods})"
            : $"VWMA({lookbackPeriods},{candlePart.ToString().ToUpperInvariant()})";

        // Validate cache size for warmup requirements
        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(Math.Max(1, lookbackPeriods - 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public CandlePart CandlePart { get; }

    /// <inheritdoc />
    public override string ToString() => Name;

    /// <inheritdoc />
    protected override (VwmaResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int index = indexHint ?? ProviderCache.IndexOf(item, true);

        // Calculate VWMA efficiently using a rolling window over ProviderCache
        // This is O(lookbackPeriods) which is constant for a given configuration
        // and maintains exact precision with Series implementation
        double? vwma = null;

        if (index + ProviderPrunedCount >= LookbackPeriods - 1)
        {
            double priceVolumeSum = 0;
            double volumeSum = 0;

            for (int p = index - LookbackPeriods + 1; p <= index; p++)
            {
                IBar bar = ProviderAt(p);
                double price = Vwma.Price(bar, CandlePart);
                double volume = (double)bar.Volume;

                priceVolumeSum += price * volume;
                volumeSum += volume;
            }

            vwma = volumeSum != 0 ? priceVolumeSum / volumeSum : null;
        }

        VwmaResult result = new(
            Timestamp: item.Timestamp,
            Vwma: vwma);

        return (result, index);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"VWMA({LookbackPeriods})");
}

public static partial class Vwma
{
    /// <summary>
    /// Converts the bar provider to a VWMA hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A VWMA hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static VwmaHub ToVwmaHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods)
        => barProvider.ToVwmaHub(lookbackPeriods, CandlePart.Close);

    /// <summary>
    /// Converts the provider to a VWMA hub using the selected bar component.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="candlePart">Bar component to weight by volume.</param>
    /// <returns>A VWMA hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="barProvider"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods or the bar component are invalid.</exception>
    /// <exception cref="OverflowException">Thrown when the bar prices that a composite <paramref name="candlePart"/> averages sum outside the <see cref="decimal"/> range.</exception>
    public static VwmaHub ToVwmaHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods,
        CandlePart candlePart)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new(barProvider, lookbackPeriods, candlePart);
    }
}
