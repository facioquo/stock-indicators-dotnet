namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a stream hub for calculating Keltner Channels.
/// </summary>
public class KeltnerHub
    : StreamHub<IBar, KeltnerResult>, IKeltner
{
    private readonly int _lookbackPeriods;

    internal KeltnerHub(
        IBarProvider<IBar> provider,
        int emaPeriods,
        double multiplier,
        int atrPeriods) : base(provider)
    {
        Keltner.Validate(emaPeriods, multiplier, atrPeriods);

        EmaPeriods = emaPeriods;
        Multiplier = multiplier;
        AtrPeriods = atrPeriods;
        _lookbackPeriods = Math.Max(emaPeriods, atrPeriods);
        EmaK = 2d / (emaPeriods + 1);
        Name = $"KELTNER({emaPeriods},{multiplier},{atrPeriods})";

        // ATR requires a prior close for TR, so atrPeriods needs +1
        ValidateCacheSize(Math.Max(emaPeriods, atrPeriods + 1), Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int EmaPeriods { get; init; }

    /// <inheritdoc/>
    public double Multiplier { get; init; }

    /// <inheritdoc/>
    public int AtrPeriods { get; init; }

    /// <inheritdoc/>
    public double EmaK { get; private init; }

    /// <inheritdoc/>
    protected override (KeltnerResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (i < _lookbackPeriods - 1)
        {
            return (new KeltnerResult(item.Timestamp), i);
        }

        // warmup rows are blank, so the first calculated row replays each kernel from its seed
        KeltnerResult prior = Cache[i - 1];

        double ema = prior.Centerline is double prevEma
            ? Ema.Increment(EmaK, prevEma, (double)item.Close)
            : ReplayEma(i);

        double atr = prior.Atr is double prevAtr
            ? Atr.Increment(AtrPeriods, (double)item.High, (double)item.Low, (double)ProviderCache[i - 1].Close, prevAtr)
            : ReplayAtr(i);

        return (Keltner.ToResult(item.Timestamp, ema.NaN2Null(), atr.NaN2Null(), Multiplier), i);
    }

    private double ReplayEma(int i)
    {
        double ema = Sma.Increment(ProviderCache, EmaPeriods, EmaPeriods - 1);

        for (int p = EmaPeriods; p <= i; p++)
        {
            ema = Ema.Increment(EmaK, ema, (double)ProviderCache[p].Close);
        }

        return ema;
    }

    private double ReplayAtr(int i)
    {
        if (i < AtrPeriods)
        {
            return double.NaN;
        }

        // seeded as the average TR of periods 1 through AtrPeriods, as in the Series
        double sumTr = 0;
        for (int p = 1; p <= AtrPeriods; p++)
        {
            sumTr += Tr.Increment(
                (double)ProviderCache[p].High,
                (double)ProviderCache[p].Low,
                (double)ProviderCache[p - 1].Close);
        }

        double atr = sumTr / AtrPeriods;

        for (int p = AtrPeriods + 1; p <= i; p++)
        {
            IBar bar = ProviderCache[p];
            atr = Atr.Increment(AtrPeriods, (double)bar.High, (double)bar.Low, (double)ProviderCache[p - 1].Close, atr);
        }

        return atr;
    }
}

public static partial class Keltner
{
    /// <summary>
    /// Creates a Keltner Channels streaming hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="emaPeriods">Number of periods for the EMA.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="atrPeriods">Number of periods for the ATR.</param>
    /// <returns>An instance of <see cref="KeltnerHub"/>.</returns>
    public static KeltnerHub ToKeltnerHub(
        this IBarProvider<IBar> barProvider,
        int emaPeriods = 20,
        double multiplier = 2,
        int atrPeriods = 10)
        => new(barProvider, emaPeriods, multiplier, atrPeriods);
}
