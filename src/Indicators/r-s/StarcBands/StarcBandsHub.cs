namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a stream hub for calculating STARC Bands.
/// </summary>
public class StarcBandsHub
    : StreamHub<IBar, StarcBandsResult>, IStarcBands
{
    private double _prevAtr = double.NaN;

    // ATR after the provider items pruned so far; a rollback replays from it
    private double _boundaryAtr = double.NaN;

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
        KeepPruneBoundary(Math.Max(smaPeriods, atrPeriods + 1));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int SmaPeriods { get; }

    /// <inheritdoc/>
    public double Multiplier { get; }

    /// <inheritdoc/>
    public int AtrPeriods { get; }

    /// <inheritdoc/>
    protected override (StarcBandsResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        _prevAtr = NextAtr(i, _prevAtr);

        StarcBandsResult r = StarcBands.ToResult(
            item.Timestamp,
            Sma.Increment(ProviderHistory, SmaPeriods, ProviderHistoryIndex(i)).NaN2Null(),
            _prevAtr.NaN2Null(),
            Multiplier);

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _prevAtr = _boundaryAtr;

        for (int i = 0; i <= restoreIndex; i++)
        {
            _prevAtr = NextAtr(i, _prevAtr);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            _boundaryAtr = NextAtr(p, _boundaryAtr);
        }
    }

    private double NextAtr(int i, double prevAtr)
        => i + ProviderPrunedCount < AtrPeriods
            ? double.NaN
            : Atr.Increment(AtrPeriods, ProviderHistory, ProviderHistoryIndex(i), prevAtr);

    // the ATR at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => writer.Write(_boundaryAtr);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
    {
        double boundaryAtr = reader.ReadDouble();
        return () => _boundaryAtr = boundaryAtr;
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"STARC({SmaPeriods},{Multiplier},{AtrPeriods})");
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
