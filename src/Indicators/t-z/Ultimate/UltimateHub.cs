namespace FacioQuo.Stock.Indicators;

/// <inheritdoc />
public class UltimateHub
    : ChainHub<IBar, UltimateResult>, IUltimate
{
    private readonly UltimateState _state;

    internal UltimateHub(
        IBarProvider<IBar> provider,
        int shortPeriods,
        int middlePeriods,
        int longPeriods)
        : base(provider)
    {
        Ultimate.Validate(shortPeriods, middlePeriods, longPeriods);
        ShortPeriods = shortPeriods;
        MiddlePeriods = middlePeriods;
        LongPeriods = longPeriods;
        Name = $"UO({shortPeriods},{middlePeriods},{longPeriods})";

        _state = new UltimateState(shortPeriods, middlePeriods, longPeriods);

        // the oscillator needs a prior close for each bar of the long window
        ValidateCacheSize(longPeriods + 1, Name);
        KeepPruneBoundary(longPeriods + 1);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int ShortPeriods { get; }

    /// <inheritdoc/>
    public int MiddlePeriods { get; }

    /// <inheritdoc/>
    public int LongPeriods { get; }

    /// <inheritdoc/>
    protected override (UltimateResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double ultimate = _state.Increment((double)item.High, (double)item.Low, (double)item.Close);

        return (new UltimateResult(item.Timestamp, ultimate.NaN2Null()), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        for (int p = FirstProviderAt(restoreIndex - LongPeriods); p <= restoreIndex; p++)
        {
            IBar bar = ProviderAt(p);
            _ = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"UO({ShortPeriods},{MiddlePeriods},{LongPeriods})");
}

public static partial class Ultimate
{
    /// <summary>
    /// Converts the provided bar provider to an Ultimate Oscillator hub with the specified periods.
    /// </summary>
    /// <param name="barProvider">Bar provider to convert.</param>
    /// <param name="shortPeriods">Number of short lookback periods.</param>
    /// <param name="middlePeriods">Number of middle lookback periods.</param>
    /// <param name="longPeriods">Number of long lookback periods.</param>
    /// <returns>An instance of <see cref="UltimateHub"/>.</returns>
    public static UltimateHub ToUltimateHub(
        this IBarProvider<IBar> barProvider,
        int shortPeriods = 7,
        int middlePeriods = 14,
        int longPeriods = 28)
             => new(barProvider, shortPeriods, middlePeriods, longPeriods);
}
