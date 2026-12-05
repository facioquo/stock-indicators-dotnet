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

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc/>
    protected override (AtrResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (i == 0)
        {
            return (new AtrResult(item.Timestamp), i);
        }

        double prevClose = (double)ProviderCache[i - 1].Close;
        double? prevAtr = Cache[i - 1].Atr;

        // re/initialize as average TR, if necessary
        if (prevAtr is null && i >= LookbackPeriods)
        {
            double atr = Atr.Increment(LookbackPeriods, ProviderCache, i, double.NaN);

            AtrResult init = new(
                item.Timestamp,
                Tr.Increment((double)item.High, (double)item.Low, prevClose),
                atr,
                atr / (double)item.Close * 100);

            return (init, i);
        }

        return (Atr.Increment(LookbackPeriods, item, prevClose, prevAtr), i);
    }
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
