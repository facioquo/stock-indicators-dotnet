namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a stream hub for calculating the Ichimoku Cloud indicator.
/// </summary>
public class IchimokuHub
    : StreamHub<IBar, IchimokuResult>, IIchimoku
{
    private CircularDoubleBuffer _tenkanHighs;
    private CircularDoubleBuffer _tenkanLows;
    private CircularDoubleBuffer _kijunHighs;
    private CircularDoubleBuffer _kijunLows;

    // Senkou Span B windows trail the current bar by SenkouOffset
    private CircularDoubleBuffer _senkouBHighs;
    private CircularDoubleBuffer _senkouBLows;

    internal IchimokuHub(
        IBarProvider<IBar> provider,
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int senkouOffset,
        int chikouOffset)
        : base(provider)
    {
        Ichimoku.Validate(
            tenkanPeriods,
            kijunPeriods,
            senkouBPeriods,
            senkouOffset,
            chikouOffset);

        TenkanPeriods = tenkanPeriods;
        KijunPeriods = kijunPeriods;
        SenkouBPeriods = senkouBPeriods;
        SenkouOffset = senkouOffset;
        ChikouOffset = chikouOffset;

        Name = $"ICHIMOKU({tenkanPeriods},{kijunPeriods},{senkouBPeriods})";

        _tenkanHighs = new CircularDoubleBuffer(tenkanPeriods);
        _tenkanLows = new CircularDoubleBuffer(tenkanPeriods);
        _kijunHighs = new CircularDoubleBuffer(kijunPeriods);
        _kijunLows = new CircularDoubleBuffer(kijunPeriods);
        _senkouBHighs = new CircularDoubleBuffer(senkouBPeriods);
        _senkouBLows = new CircularDoubleBuffer(senkouBPeriods);

        ValidateCacheSize(
            Ichimoku.WarmupPeriod(tenkanPeriods, kijunPeriods, senkouBPeriods, senkouOffset), Name);

        // the lagged Senkou B window reaches furthest back, past the cache head
        KeepPruneBoundary(Math.Max(Math.Max(tenkanPeriods, kijunPeriods), senkouOffset + senkouBPeriods));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int TenkanPeriods { get; }

    /// <inheritdoc/>
    public int KijunPeriods { get; }

    /// <inheritdoc/>
    public int SenkouBPeriods { get; }

    /// <inheritdoc/>
    public int SenkouOffset { get; }

    /// <inheritdoc/>
    public int ChikouOffset { get; }

    /// <summary>
    /// Adds a bar, then sets this bar's close as the lagging span of the result
    /// <see cref="ChikouOffset"/> periods back.
    /// </summary>
    /// <param name="item">New item from provider.</param>
    /// <param name="notify">Whether to notify observers.</param>
    /// <param name="indexHint">Provider index hint.</param>
    public override void OnAdd(IBar item, bool notify, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (CacheLock)
        {
            base.OnAdd(item, notify, indexHint);

            if (ChikouOffset == 0)
            {
                return;
            }

            int providerIndex = indexHint ?? ProviderCache.IndexOf(item, true);
            int backfillProviderIndex = providerIndex - ChikouOffset;

            if (backfillProviderIndex < 0)
            {
                return;
            }

            DateTime backfillTimestamp = ProviderCache[backfillProviderIndex].Timestamp;
            int backfillCacheIndex = Cache.IndexOf(backfillTimestamp, false);

            if (backfillCacheIndex < 0)
            {
                return;
            }

            IchimokuResult pastResult = Cache[backfillCacheIndex];
            double chikouClose = (double)ProviderCache[providerIndex].Close;

            // during rebuilds (notify=false), always update to ensure correctness
            if (!notify || pastResult.ChikouSpan != chikouClose)
            {
                Cache[backfillCacheIndex] = pastResult with { ChikouSpan = chikouClose };

                // a revised forward bar changed an already published value
                if (notify && pastResult.ChikouSpan.HasValue)
                {
                    NotifyObserversOnRebuild(backfillTimestamp);
                }
            }
        }
    }

    /// <inheritdoc/>
    protected override (IchimokuResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        _tenkanHighs.Add((double)item.High);
        _tenkanLows.Add((double)item.Low);
        _kijunHighs.Add((double)item.High);
        _kijunLows.Add((double)item.Low);

        if (i + ProviderPrunedCount >= SenkouOffset)
        {
            IBar lagged = ProviderAt(i - SenkouOffset);
            _senkouBHighs.Add((double)lagged.High);
            _senkouBLows.Add((double)lagged.Low);
        }

        double? tenkanSen = Ichimoku.Midpoint(_tenkanHighs, _tenkanLows);
        double? kijunSen = Ichimoku.Midpoint(_kijunHighs, _kijunLows);

        double? senkouSpanA = null;
        int senkouStartPeriod = Math.Max(
            2 * SenkouOffset,
            Math.Max(TenkanPeriods, KijunPeriods)) - 1;

        if (i + ProviderPrunedCount >= senkouStartPeriod)
        {
            if (SenkouOffset == 0)
            {
                senkouSpanA = (tenkanSen + kijunSen) / 2d;
            }
            else
            {
                IchimokuResult skq = ResultAt(i - SenkouOffset);
                senkouSpanA = (skq.TenkanSen + skq.KijunSen) / 2d;
            }
        }

        // forward-looking: the close ChikouOffset periods ahead, once it arrives
        int chikouIndex = i + ChikouOffset;
        double? chikouSpan = chikouIndex < ProviderCache.Count
            ? (double)ProviderCache[chikouIndex].Close
            : null;

        IchimokuResult r = new(
            Timestamp: item.Timestamp,
            TenkanSen: tenkanSen,
            KijunSen: kijunSen,
            SenkouSpanA: senkouSpanA,
            SenkouSpanB: Ichimoku.Midpoint(_senkouBHighs, _senkouBLows),
            ChikouSpan: chikouSpan);

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        Refill(ref _tenkanHighs, ref _tenkanLows, restoreIndex);
        Refill(ref _kijunHighs, ref _kijunLows, restoreIndex);
        Refill(ref _senkouBHighs, ref _senkouBLows, restoreIndex - SenkouOffset);

        // after a removal, null the lagging spans that now point past the last bar
        if (ChikouOffset > 0)
        {
            for (int i = Math.Max(0, ProviderCache.Count - ChikouOffset); i < Cache.Count; i++)
            {
                IchimokuResult result = Cache[i];
                if (result.ChikouSpan is not null)
                {
                    Cache[i] = result with { ChikouSpan = null };
                }
            }
        }
    }

    private void Refill(ref CircularDoubleBuffer highs, ref CircularDoubleBuffer lows, int last)
    {
        highs.Clear();
        lows.Clear();

        for (int p = FirstProviderAt(last + 1 - highs.Capacity); p <= last; p++)
        {
            IBar bar = ProviderAt(p);
            highs.Add((double)bar.High);
            lows.Add((double)bar.Low);
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ICHIMOKU({TenkanPeriods},{KijunPeriods},{SenkouBPeriods},{SenkouOffset},{ChikouOffset})");
}

public static partial class Ichimoku
{
    /// <summary>
    /// Converts a bar provider to an Ichimoku hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <returns>An Ichimoku hub.</returns>
    public static IchimokuHub ToIchimokuHub(
        this IBarProvider<IBar> barProvider,
        int tenkanPeriods = 9,
        int kijunPeriods = 26,
        int senkouBPeriods = 52)
        => new(barProvider, tenkanPeriods, kijunPeriods, senkouBPeriods, kijunPeriods, kijunPeriods);

    /// <summary>
    /// Converts a bar provider to an Ichimoku hub with specified parameters.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="offsetPeriods">Number of periods for the offset.</param>
    /// <returns>An Ichimoku hub.</returns>
    public static IchimokuHub ToIchimokuHub(
        this IBarProvider<IBar> barProvider,
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int offsetPeriods)
        => new(barProvider, tenkanPeriods, kijunPeriods, senkouBPeriods, offsetPeriods, offsetPeriods);
}
