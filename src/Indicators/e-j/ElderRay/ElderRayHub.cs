namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Elder Ray indicator using a stream hub.
/// </summary>
public class ElderRayHub
    : StreamHub<IBar, ElderRayResult>, IElderRay
{
    private readonly double _k;

    internal ElderRayHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods) : base(provider)
    {
        ElderRay.Validate(lookbackPeriods);

        LookbackPeriods = lookbackPeriods;
        _k = 2d / (lookbackPeriods + 1);
        Name = $"ELDER-RAY({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(Math.Max(1, lookbackPeriods - 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (ElderRayResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        // EMA re/initializes as an SMA after warmup or a null
        double? ema = (i + ProviderPrunedCount >= LookbackPeriods - 1
            ? HasResultAt(i - 1) && ResultAt(i - 1).Ema is double prevEma
                ? Ema.Increment(_k, prevEma, (double)item.Close)
                : Sma.Increment(ProviderHistory, LookbackPeriods, ProviderHistoryIndex(i))
            : double.NaN).NaN2Null();

        ElderRayResult r = new(
            Timestamp: item.Timestamp,
            Ema: ema,
            BullPower: (double)item.High - ema,
            BearPower: (double)item.Low - ema);

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ELDER-RAY({LookbackPeriods})");
}

public static partial class ElderRay
{
    /// <summary>
    /// Creates an Elder Ray streaming hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Number of periods to look back for the calculation. Default is 13.</param>
    /// <returns>An Elder Ray hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static ElderRayHub ToElderRayHub(
       this IBarProvider<IBar> barProvider,
       int lookbackPeriods = 13)
           => new(barProvider, lookbackPeriods);
}
