namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a hub for Inverted Hammer candlestick pattern detection.
/// </summary>
public class InvertedHammerHub
    : StreamHub<IBar, CandleResult>, IInvertedHammer
{
    private readonly HammerState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly HammerState _boundary;

    // recent trends for O(1) near-tail rollback
    private readonly RollbackRing<double> _rollback = new();

    internal InvertedHammerHub(
        IStreamObservable<IBar> provider,
        double minWickRatio,
        double maxOppositeWickPercent,
        int trendPeriods) : base(provider)
    {
        InvertedHammer.Validate(minWickRatio, maxOppositeWickPercent, trendPeriods);
        MinWickRatio = minWickRatio;
        MaxOppositeWickPercent = maxOppositeWickPercent;
        TrendPeriods = trendPeriods;

        _state = new HammerState(minWickRatio, maxOppositeWickPercent, trendPeriods, inverted: true);
        _boundary = new HammerState(minWickRatio, maxOppositeWickPercent, trendPeriods, inverted: true);

        Name = $"INVERTED-HAMMER({minWickRatio},{maxOppositeWickPercent},{trendPeriods})";

        // the first bar with a trend follows the bars that seed it
        ValidateCacheSize(trendPeriods + 1, Name);
        KeepPruneBoundary(1);

        Reinitialize();
    }

    /// <inheritdoc/>
    public double MinWickRatio { get; }

    /// <inheritdoc/>
    public double MaxOppositeWickPercent { get; }

    /// <inheritdoc/>
    public int TrendPeriods { get; }

    /// <inheritdoc/>
    protected override (CandleResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        CandleResult result = _state.Increment(item, HasResultAt(i - 1) ? ResultAt(i - 1) : null);
        _rollback.Add(item.Timestamp, _state.Capture());

        return (result, i);
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = 0; p < providerCount; p++)
        {
            _boundary.Add((double)ProviderCache[p].Close);
        }
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        // O(1) fast path: restore the trend recorded when the restore-point item was processed;
        // while it seeds, the state also holds the closes so far, which only a replay restores
        if (restoreIndex >= 0
            && _rollback.TryGet(ProviderCache[restoreIndex].Timestamp, out double trend)
            && !double.IsNaN(trend))
        {
            _state.Restore(trend);
            return;
        }

        _state.CopyFrom(_boundary);

        for (int i = 0; i <= restoreIndex; i++)
        {
            _state.Add((double)ProviderCache[i].Close);
        }
    }

    // the state at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => _boundary.Write(writer);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
        => _boundary.Read(reader);

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"INVERTED-HAMMER({MinWickRatio},{MaxOppositeWickPercent},{TrendPeriods})");
}

public static partial class InvertedHammer
{
    /// <summary>
    /// Creates an Inverted Hammer hub from a bar provider.
    /// </summary>
    /// <param name="provider">Bar provider.</param>
    /// <param name="minWickRatio">Minimum upper wick size, as a multiple of the body. Default is 2.</param>
    /// <param name="maxOppositeWickPercent">Maximum lower wick size, as a percent of total candle size. Default is 10.</param>
    /// <param name="trendPeriods">Number of periods in the EMA that sets the trend. Default is 10.</param>
    /// <returns>An Inverted Hammer hub.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any parameter is out of range.</exception>
    /// <exception cref="OverflowException">Thrown when a bar the provider already holds has a body that, multiplied by the minimum wick ratio to test its shape, is outside the <see cref="decimal"/> range.</exception>
    public static InvertedHammerHub ToInvertedHammerHub(
        this IStreamObservable<IBar> provider,
        double minWickRatio = 2,
        double maxOppositeWickPercent = 10,
        int trendPeriods = 10)
        => new(provider, minWickRatio, maxOppositeWickPercent, trendPeriods);
}
