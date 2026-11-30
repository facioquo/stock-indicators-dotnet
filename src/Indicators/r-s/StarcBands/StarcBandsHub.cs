namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a stream hub for calculating STARC Bands.
/// </summary>
public class StarcBandsHub
    : StreamHub<IBar, StarcBandsResult>, IStarcBands
{
    private double _prevAtr = double.NaN;

    internal StarcBandsHub(
        IBarProvider<IBar> provider,
        int smaPeriods,
        double multiplier,
        int atrPeriods) : base(provider)
    {
        StarcBands.Validate(smaPeriods, multiplier, atrPeriods);

        SmaPeriods = smaPeriods;
        Multiplier = multiplier;
        AtrPeriods = atrPeriods;
        Name = $"STARCBANDS({smaPeriods},{multiplier},{atrPeriods})";

        // ATR initialization accesses ProviderCache[p-1], requiring atrPeriods + 1 provider items.
        ValidateCacheSize(Math.Max(smaPeriods, atrPeriods + 1), Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int SmaPeriods { get; init; }

    /// <inheritdoc/>
    public double Multiplier { get; init; }

    /// <inheritdoc/>
    public int AtrPeriods { get; init; }

    /// <inheritdoc/>
    protected override (StarcBandsResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        _prevAtr = NextAtr(i);

        StarcBandsResult r = StarcBands.ToResult(
            item.Timestamp,
            Sma.Increment(ProviderCache, SmaPeriods, i).NaN2Null(),
            _prevAtr.NaN2Null(),
            Multiplier);

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _prevAtr = double.NaN;

        for (int i = 1; i <= restoreIndex; i++)
        {
            _prevAtr = NextAtr(i);
        }
    }

    /// <summary>
    /// Advances the ATR from <see cref="_prevAtr"/> to the period at <paramref name="i"/>,
    /// seeded as the average TR of periods 1 through <see cref="AtrPeriods"/>, as in the Series.
    /// </summary>
    /// <param name="i">Provider index of the period.</param>
    /// <returns>The ATR, or NaN during warmup.</returns>
    private double NextAtr(int i)
    {
        if (i < AtrPeriods)
        {
            return double.NaN;
        }

        if (i > AtrPeriods)
        {
            IBar bar = ProviderCache[i];
            return Atr.Increment(AtrPeriods, (double)bar.High, (double)bar.Low, (double)ProviderCache[i - 1].Close, _prevAtr);
        }

        double sumTr = 0;
        for (int p = 1; p <= AtrPeriods; p++)
        {
            sumTr += Tr.Increment(
                (double)ProviderCache[p].High,
                (double)ProviderCache[p].Low,
                (double)ProviderCache[p - 1].Close);
        }

        return sumTr / AtrPeriods;
    }
}

public static partial class StarcBands
{
    /// <summary>
    /// Creates a STARC Bands streaming hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="smaPeriods">Number of periods for the SMA.</param>
    /// <param name="multiplier">Multiplier for the ATR.</param>
    /// <param name="atrPeriods">Number of periods for the ATR.</param>
    /// <returns>An instance of <see cref="StarcBandsHub"/>.</returns>
    public static StarcBandsHub ToStarcBandsHub(
        this IBarProvider<IBar> barProvider,
        int smaPeriods = 5,
        double multiplier = 2,
        int atrPeriods = 10)
        => new(barProvider, smaPeriods, multiplier, atrPeriods);
}
