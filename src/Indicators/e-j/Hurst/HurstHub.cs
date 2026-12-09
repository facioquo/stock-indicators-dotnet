namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides streaming calculation of the Hurst Exponent indicator.
/// </summary>
public class HurstHub
    : ChainHub<IReusable, HurstResult>, IHurst
{
    private readonly Queue<double> _buffer;
    private readonly double[] _alCorrections;
    private readonly double[] _returns;

    internal HurstHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Hurst.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"HURST({lookbackPeriods})";
        _buffer = new Queue<double>(lookbackPeriods + 1);
        _alCorrections = Hurst.PrecomputeAlCorrections(lookbackPeriods);
        _returns = new double[lookbackPeriods];

        // lookbackPeriods returns need lookbackPeriods + 1 values
        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods + 1);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    protected override (HurstResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        _buffer.Update(LookbackPeriods + 1, item.Value);

        (double h, double hAl) = Hurst.Increment(_buffer, _returns, _alCorrections);

        HurstResult r = new(
            Timestamp: item.Timestamp,
            HurstExponent: h.NaN2Null(),
            HurstExponentAL: hAl.NaN2Null());

        return (r, i);
    }

    /// <summary>
    /// Restores the buffer state up to the specified timestamp.
    /// </summary>
    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _buffer.Clear();

        int startIdx = FirstProviderAt(restoreIndex - LookbackPeriods);
        for (int p = startIdx; p <= restoreIndex; p++)
        {
            _buffer.Update(LookbackPeriods + 1, ProviderAt(p).Value);
        }
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"HURST({LookbackPeriods})");
}

public static partial class Hurst
{
    /// <summary>
    /// Creates a Hurst Exponent streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Number of periods to look back for the calculation.</param>
    /// <returns>A Hurst hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static HurstHub ToHurstHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 100)
             => new(chainProvider, lookbackPeriods);
}
