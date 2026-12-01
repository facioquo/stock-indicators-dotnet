namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Calculates Ichimoku Cloud indicator from incremental bar values with buffered state management.
/// </summary>
public class IchimokuList : BufferList<IchimokuResult>, IIncrementFromBar, IIchimoku
{
    private CircularDoubleBuffer _tenkanHighs;
    private CircularDoubleBuffer _tenkanLows;
    private CircularDoubleBuffer _kijunHighs;
    private CircularDoubleBuffer _kijunLows;

    // Senkou Span B windows trail the current bar by SenkouOffset
    private CircularDoubleBuffer _senkouBHighs;
    private CircularDoubleBuffer _senkouBLows;

    // the last SenkouOffset + 1 rows, so the oldest is the row the leading spans project from
    private readonly Queue<(double? TenkanSen, double? KijunSen, double High, double Low)> _lagged;

    /// <summary>
    /// Initializes a new instance of the <see cref="IchimokuList"/> class, offsetting both
    /// spans by <paramref name="kijunPeriods"/> as the matching Series and hub do.
    /// </summary>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line), and for both offsets.</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is invalid.</exception>
    public IchimokuList(
        int tenkanPeriods = 9,
        int kijunPeriods = 26,
        int senkouBPeriods = 52)
        : this(tenkanPeriods, kijunPeriods, senkouBPeriods, kijunPeriods, kijunPeriods) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="IchimokuList"/> class with one offset for both spans.
    /// </summary>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="offsetPeriods">Number of periods for both the Senkou and Chikou offsets.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is invalid.</exception>
    public IchimokuList(
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int offsetPeriods)
        : this(tenkanPeriods, kijunPeriods, senkouBPeriods, offsetPeriods, offsetPeriods) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="IchimokuList"/> class.
    /// </summary>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="senkouOffset">Number of periods for the Senkou offset.</param>
    /// <param name="chikouOffset">Number of periods for the Chikou offset.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is invalid.</exception>
    public IchimokuList(
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int senkouOffset,
        int chikouOffset)
    {
        Ichimoku.Validate(tenkanPeriods, kijunPeriods, senkouBPeriods, senkouOffset, chikouOffset);

        TenkanPeriods = tenkanPeriods;
        KijunPeriods = kijunPeriods;
        SenkouBPeriods = senkouBPeriods;
        SenkouOffset = senkouOffset;
        ChikouOffset = chikouOffset;

        _tenkanHighs = new CircularDoubleBuffer(tenkanPeriods);
        _tenkanLows = new CircularDoubleBuffer(tenkanPeriods);
        _kijunHighs = new CircularDoubleBuffer(kijunPeriods);
        _kijunLows = new CircularDoubleBuffer(kijunPeriods);
        _senkouBHighs = new CircularDoubleBuffer(senkouBPeriods);
        _senkouBLows = new CircularDoubleBuffer(senkouBPeriods);
        _lagged = new(senkouOffset + 1);

        Name = $"ICHIMOKU({tenkanPeriods}, {kijunPeriods}, {senkouBPeriods}, {senkouOffset}, {chikouOffset})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="IchimokuList"/> class with initial bars.
    /// </summary>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="senkouOffset">Number of periods for the Senkou offset.</param>
    /// <param name="chikouOffset">Number of periods for the Chikou offset.</param>
    /// <param name="bars">Initial bars to populate the list.</param>
    public IchimokuList(
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int senkouOffset,
        int chikouOffset,
        IReadOnlyList<IBar> bars)
        : this(tenkanPeriods, kijunPeriods, senkouBPeriods, senkouOffset, chikouOffset) => Add(bars);

    /// <inheritdoc/>
    public int TenkanPeriods { get; init; }

    /// <inheritdoc/>
    public int KijunPeriods { get; init; }

    /// <inheritdoc/>
    public int SenkouBPeriods { get; init; }

    /// <inheritdoc/>
    public int SenkouOffset { get; init; }

    /// <inheritdoc/>
    public int ChikouOffset { get; init; }

    /// <summary>
    /// Adds a new bar to the Ichimoku list.
    /// </summary>
    /// <param name="bar">Bar to add.</param>
    /// <exception cref="ArgumentNullException">Thrown when the bar is null.</exception>
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        AddInternal(Calculate(bar, chikouSpan: null));

        // this close is the lagging span of the result ChikouOffset periods back
        if (Count > ChikouOffset)
        {
            int pastIndex = Count - ChikouOffset - 1;
            IchimokuResult pastResult = this[pastIndex];
            IchimokuResult updatedResult = pastResult with { ChikouSpan = (double)bar.Close };
            UpdateInternal(pastIndex, updatedResult);
        }
    }

    /// <summary>
    /// Adds a list of bars to the Ichimoku list.
    /// </summary>
    /// <param name="bars">List of bars to add.</param>
    /// <exception cref="ArgumentNullException">Thrown when the bars list is null.</exception>
    public void Add(IReadOnlyList<IBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);

        // within a batch the lagging span is known up front: the close ChikouOffset bars ahead
        for (int i = 0; i < bars.Count; i++)
        {
            int futureIndex = i + ChikouOffset;
            double? chikouSpan = futureIndex < bars.Count ? (double)bars[futureIndex].Close : null;

            AddInternal(Calculate(bars[i], chikouSpan));
        }
    }

    /// <summary>
    /// Clears the list and resets internal buffers so the instance can be reused.
    /// </summary>
    public override void Clear()
    {
        base.Clear();

        _tenkanHighs.Clear();
        _tenkanLows.Clear();
        _kijunHighs.Clear();
        _kijunLows.Clear();
        _senkouBHighs.Clear();
        _senkouBLows.Clear();
        _lagged.Clear();
    }

    /// <summary>
    /// Calculates the result for one bar from the rolling windows.
    /// </summary>
    /// <param name="bar">Bar to calculate from.</param>
    /// <param name="chikouSpan">Lagging span for this row when it is known up front.</param>
    /// <returns>The result for the bar.</returns>
    private IchimokuResult Calculate(IBar bar, double? chikouSpan)
    {
        double high = (double)bar.High;
        double low = (double)bar.Low;

        _tenkanHighs.Add(high);
        _tenkanLows.Add(low);
        _kijunHighs.Add(high);
        _kijunLows.Add(low);

        double? tenkanSen = Ichimoku.Midpoint(_tenkanHighs, _tenkanLows);
        double? kijunSen = Ichimoku.Midpoint(_kijunHighs, _kijunLows);

        _lagged.Update(SenkouOffset + 1, (tenkanSen, kijunSen, high, low));

        double? senkouSpanA = null;

        if (_lagged.Count == SenkouOffset + 1)
        {
            (double? laggedTenkan, double? laggedKijun, double laggedHigh, double laggedLow) = _lagged.Peek();

            _senkouBHighs.Add(laggedHigh);
            _senkouBLows.Add(laggedLow);

            int senkouStartPeriod = Math.Max(
                2 * SenkouOffset,
                Math.Max(TenkanPeriods, KijunPeriods)) - 1;

            if (TotalCount >= senkouStartPeriod)
            {
                senkouSpanA = (laggedTenkan + laggedKijun) / 2d;
            }
        }

        return new IchimokuResult(
            Timestamp: bar.Timestamp,
            TenkanSen: tenkanSen,
            KijunSen: kijunSen,
            SenkouSpanA: senkouSpanA,
            SenkouSpanB: Ichimoku.Midpoint(_senkouBHighs, _senkouBLows),
            ChikouSpan: chikouSpan);
    }
}

public static partial class Ichimoku
{
    /// <summary>
    /// Creates a buffer list for Ichimoku Cloud calculations, offsetting both spans by
    /// <paramref name="kijunPeriods"/> as <see cref="ToIchimoku(IReadOnlyList{IBar}, int, int, int)"/> does.
    /// </summary>
    /// <param name="bars">Historical price bars.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line). Default is 9.</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line), and for both offsets. Default is 26.</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B). Default is 52.</param>
    /// <returns>An IchimokuList instance pre-populated with historical data.</returns>
    /// <exception cref="ArgumentNullException">Thrown when bars is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static IchimokuList ToIchimokuList(
        this IReadOnlyList<IBar> bars,
        int tenkanPeriods = 9,
        int kijunPeriods = 26,
        int senkouBPeriods = 52)
        => new(tenkanPeriods, kijunPeriods, senkouBPeriods) { bars };

    /// <summary>
    /// Creates a buffer list for Ichimoku Cloud calculations with one offset for both spans.
    /// </summary>
    /// <param name="bars">Historical price bars.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="offsetPeriods">Number of periods for both the Senkou and Chikou offsets.</param>
    /// <returns>An IchimokuList instance pre-populated with historical data.</returns>
    /// <exception cref="ArgumentNullException">Thrown when bars is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static IchimokuList ToIchimokuList(
        this IReadOnlyList<IBar> bars,
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int offsetPeriods)
        => new(tenkanPeriods, kijunPeriods, senkouBPeriods, offsetPeriods) { bars };

    /// <summary>
    /// Creates a buffer list for Ichimoku Cloud calculations.
    /// </summary>
    /// <param name="bars">Historical price bars.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="senkouOffset">Number of periods for the Senkou offset.</param>
    /// <param name="chikouOffset">Number of periods for the Chikou offset.</param>
    /// <returns>An IchimokuList instance pre-populated with historical data.</returns>
    /// <exception cref="ArgumentNullException">Thrown when bars is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static IchimokuList ToIchimokuList(
        this IReadOnlyList<IBar> bars,
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int senkouOffset,
        int chikouOffset)
        => new(tenkanPeriods, kijunPeriods, senkouBPeriods, senkouOffset, chikouOffset) { bars };
}
