namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Donchian Channels using a stream hub.
/// </summary>
public static partial class Donchian
{
    /// <summary>
    /// Creates a Donchian Channels streaming hub from a bars provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An instance of <see cref="DonchianHub"/>.</returns>
    public static DonchianHub ToDonchianHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 20)
        => new(barProvider, lookbackPeriods);
}

/// <summary>
/// Streaming hub for Donchian Channels.
/// </summary>
public class DonchianHub
    : StreamHub<IBar, DonchianResult>, IDonchian
{
    private CircularDoubleBuffer _highBuffer;
    private CircularDoubleBuffer _lowBuffer;

    internal DonchianHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods) : base(provider)
    {
        Donchian.Validate(lookbackPeriods);

        LookbackPeriods = lookbackPeriods;
        Name = $"DONCHIAN({lookbackPeriods})";
        _highBuffer = new CircularDoubleBuffer(lookbackPeriods);
        _lowBuffer = new CircularDoubleBuffer(lookbackPeriods);

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (DonchianResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        // the channel spans the prior periods, so read it before adding this bar
        DonchianResult r = _highBuffer.IsFull
            ? Donchian.ToResult(item.Timestamp, _highBuffer.GetMax(), _lowBuffer.GetMin())
            : new DonchianResult(item.Timestamp);

        _highBuffer.Add((double)item.High);
        _lowBuffer.Add((double)item.Low);

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _highBuffer.Clear();
        _lowBuffer.Clear();

        for (int p = FirstProviderAt(restoreIndex + 1 - LookbackPeriods); p <= restoreIndex; p++)
        {
            IBar bar = ProviderAt(p);
            _highBuffer.Add((double)bar.High);
            _lowBuffer.Add((double)bar.Low);
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"DONCHIAN({LookbackPeriods})");
}
