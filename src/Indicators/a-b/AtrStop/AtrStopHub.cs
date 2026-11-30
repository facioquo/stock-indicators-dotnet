namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for ATR Trailing Stop using a stream hub.
/// </summary>
public class AtrStopHub
    : StreamHub<IBar, AtrStopResult>, IAtrStop
{
    private readonly AtrStopState _state;

    internal AtrStopHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods,
        double multiplier,
        EndType endType) : base(provider)
    {
        AtrStop.Validate(lookbackPeriods, multiplier);

        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;
        EndType = endType;
        _state = new AtrStopState(multiplier, endType);
        Name = $"ATR-STOP({lookbackPeriods},{multiplier},{endType.ToString().ToUpperInvariant()})";

        ValidateCacheSize(lookbackPeriods + 1, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc/>
    public double Multiplier { get; init; }

    /// <inheritdoc/>
    public EndType EndType { get; init; }

    /// <inheritdoc/>
    protected override (AtrStopResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (i < LookbackPeriods)
        {
            return (new AtrStopResult(item.Timestamp), i);
        }

        BarD bar = item.ToBarD();
        double prevClose = (double)ProviderCache[i - 1].Close;
        bool isFirst = i == LookbackPeriods;

        double atr = isFirst
            ? Atr.Increment(LookbackPeriods, ProviderCache, i, double.NaN)
            : Atr.Increment(LookbackPeriods, bar.High, bar.Low, prevClose, Cache[i - 1].Atr.Null2NaN());

        return (_state.Increment(isFirst, bar, prevClose, atr), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        if (restoreIndex < LookbackPeriods)
        {
            _state.Reset();
            return;
        }

        // the prior stop holds the direction and its own band
        AtrStopResult r = Cache[restoreIndex];
        _state.Restore(r.AtrStop >= r.SellStop, r.BuyStop ?? default, r.SellStop ?? default);
    }
}

public static partial class AtrStop
{
    /// <summary>
    /// Creates an ATR Stop hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Number of lookback periods.</param>
    /// <param name="multiplier">ATR multiplier.</param>
    /// <param name="endType">Price end type to use.</param>
    /// <returns>An instance of <see cref="AtrStopHub"/>.</returns>
    public static AtrStopHub ToAtrStopHub(
       this IBarProvider<IBar> barProvider,
       int lookbackPeriods = 21,
       double multiplier = 3,
       EndType endType = EndType.Close)
           => new(barProvider, lookbackPeriods, multiplier, endType);
}
