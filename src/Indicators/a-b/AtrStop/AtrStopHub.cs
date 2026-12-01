namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for ATR Trailing Stop using a stream hub.
/// </summary>
public class AtrStopHub
    : StreamHub<IBar, AtrStopResult>, IAtrStop
{
    private readonly AtrStopState _state;

    // recent state snapshots for O(1) near-tail rollback
    private readonly RollbackRing<(bool IsBullish, double UpperBand, double LowerBand)> _rollback = new();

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

        double prevAtr = Cache[i - 1].Atr.Null2NaN();
        double atr = Atr.Increment(LookbackPeriods, ProviderCache, i, prevAtr);
        AtrStopResult r = Increment(i, double.IsNaN(prevAtr), atr);

        _rollback.Add(item.Timestamp, _state.Capture());

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        if (restoreIndex < LookbackPeriods)
        {
            return;
        }

        // O(1) fast path: restore the snapshot recorded when the restore-point item was processed
        if (_rollback.TryGet(
            ProviderCache[restoreIndex].Timestamp,
            out (bool IsBullish, double UpperBand, double LowerBand) snapshot))
        {
            _state.Restore(snapshot);
            return;
        }

        // a result shows only the band of its trend, so replay both bands from the start
        for (int p = LookbackPeriods; p <= restoreIndex; p++)
        {
            _ = Increment(p, Cache[p - 1].Atr is null, Cache[p].Atr.Null2NaN());
        }
    }

    private AtrStopResult Increment(int i, bool isFirst, double atr)
        => _state.Increment(isFirst, ProviderCache[i].ToBarD(), (double)ProviderCache[i - 1].Close, atr);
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
