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
        KeepPruneBoundary(Math.Max(emaPeriods, atrPeriods + 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int EmaPeriods { get; }

    /// <inheritdoc/>
    public double Multiplier { get; }

    /// <inheritdoc/>
    public int AtrPeriods { get; }

    /// <inheritdoc/>
    public double EmaK { get; }

    /// <inheritdoc/>
    protected override (KeltnerResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (i + ProviderPrunedCount < _lookbackPeriods - 1)
        {
            return (new KeltnerResult(item.Timestamp), i);
        }

        // warmup rows are blank, so the first calculated row replays each kernel from its seed;
        // the kept prune boundary still reaches the first bar whenever that row is in the cache
        KeltnerResult prior = ResultAt(i - 1);

        double ema = prior.Centerline is double prevEma
            ? Ema.Increment(EmaK, prevEma, (double)item.Close)
            : ReplayEma(ProviderHistoryIndex(i));

        double atr = prior.Atr is double prevAtr
            ? Atr.Increment(AtrPeriods, (double)item.High, (double)item.Low, (double)ProviderAt(i - 1).Close, prevAtr)
            : ReplayAtr(ProviderHistoryIndex(i));

        return (Keltner.ToResult(item.Timestamp, ema.NaN2Null(), atr.NaN2Null(), Multiplier), i);
    }

    private double ReplayEma(int i)
    {
        double ema = Sma.Increment(ProviderHistory, EmaPeriods, EmaPeriods - 1);

        for (int p = EmaPeriods; p <= i; p++)
        {
            ema = Ema.Increment(EmaK, ema, (double)ProviderHistory[p].Close);
        }

        return ema;
    }

    private double ReplayAtr(int i)
    {
        double atr = double.NaN;

        for (int p = AtrPeriods; p <= i; p++)
        {
            atr = Atr.Increment(AtrPeriods, ProviderHistory, p, atr);
        }

        return atr;
    }

    // a correction at the cache head reads the ATR of the newest pruned result, which its JSON leaves out
    /// <inheritdoc/>
    private protected override void WritePrunedResultState(BinaryWriter writer, KeltnerResult result)
        => writer.Write(result.Atr ?? double.NaN);

    /// <inheritdoc/>
    private protected override KeltnerResult ReadPrunedResultState(BinaryReader reader, KeltnerResult result)
        => result with { Atr = reader.ReadDouble().NaN2Null() };

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"KELTNER({EmaPeriods},{Multiplier},{AtrPeriods})");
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
