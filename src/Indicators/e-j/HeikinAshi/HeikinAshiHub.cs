namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a hub for Heikin-Ashi bar transformation.
/// </summary>
public class HeikinAshiHub
    : BarProvider<IBar, HeikinAshiResult>
{
    private decimal _prevOpen;
    private decimal _prevClose;

    internal HeikinAshiHub(
        IBarProvider<IBar> provider) : base(provider)
    {
        Name = "HEIKINASHI";
        ValidateCacheSize(1, Name);
        KeepPruneBoundary(1);

        Reinitialize();
    }

    /// <inheritdoc/>
    protected override (HeikinAshiResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        if (!HasResultAt(i - 1))
        {
            _prevOpen = item.Open;
            _prevClose = item.Close;
        }

        HeikinAshiResult r = HeikinAshi.Increment(item, _prevOpen, _prevClose);

        _prevOpen = r.Open;
        _prevClose = r.Close;

        return (r, i);
    }

    /// <summary>
    /// Restores the state to the last result before or at the specified timestamp.
    /// </summary>
    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        if (Cache.Count != 0 && restoreIndex >= 0)
        {
            DateTime preserveTimestamp = ProviderCache[restoreIndex].Timestamp;

            for (int j = Cache.Count - 1; j >= 0; j--)
            {
                HeikinAshiResult c = Cache[j];
                if (c.Timestamp <= preserveTimestamp)
                {
                    _prevOpen = c.Open;
                    _prevClose = c.Close;
                    return;
                }
            }
        }

        // continue from the newest pruned result, if the head was pruned
        if (HasResultAt(-1))
        {
            HeikinAshiResult c = ResultAt(-1);
            _prevOpen = c.Open;
            _prevClose = c.Close;
            return;
        }

        // no result to continue from: seed from the first bar
        if (ProviderCache.Count > 0)
        {
            _prevOpen = ProviderCache[0].Open;
            _prevClose = ProviderCache[0].Close;
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => "HEIKIN-ASHI";
}

public static partial class HeikinAshi
{
    /// <summary>
    /// Creates a Heikin-Ashi hub from a bar provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <returns>A Heikin-Ashi hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the provider is null.</exception>
    /// <exception cref="OverflowException">Thrown when a bar's prices sum outside the <see cref="decimal"/> range.</exception>
    public static HeikinAshiHub ToHeikinAshiHub(
        this IBarProvider<IBar> barProvider)
        => new(barProvider);
}
