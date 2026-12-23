namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides functionality to calculate the Average True Range (ATR) for a series of bars.
/// </summary>
public class AtrHub
    : ChainHub<IBar, AtrResult>, IAtr
{
    internal AtrHub(IBarProvider<IBar> provider,
        int lookbackPeriods)
        : base(provider)
    {
        Atr.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"ATR({lookbackPeriods})";

        // the ATR seed reads the bar before the first of LookbackPeriods true ranges
        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (AtrResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (!HasProviderAt(i - 1))
        {
            return (new AtrResult(item.Timestamp), i);
        }

        double prevClose = (double)ProviderAt(i - 1).Close;
        double? prevAtr = HasResultAt(i - 1) ? ResultAt(i - 1).Atr : null;

        // re/initialize as average TR, if necessary
        if (prevAtr is null && i + ProviderPrunedCount >= LookbackPeriods)
        {
            double atr = Atr.Increment(LookbackPeriods, ProviderHistory, ProviderHistoryIndex(i), double.NaN);
            double close = (double)item.Close;

            AtrResult init = new(
                item.Timestamp,
                Tr.Increment((double)item.High, (double)item.Low, prevClose),
                atr,
                close == 0 ? null : atr / close * 100);

            return (init, i);
        }

        return (Atr.Increment(LookbackPeriods, item, prevClose, prevAtr), i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ATR({LookbackPeriods})");
}

public static partial class Atr
{
    /// <summary>
    /// Converts the provided bar provider to an ATR hub with the specified lookback periods.
    /// </summary>
    /// <param name="barProvider">Bar provider to convert.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An instance of <see cref="AtrHub"/>.</returns>
    public static AtrHub ToAtrHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 14)
             => new(barProvider, lookbackPeriods);
}
