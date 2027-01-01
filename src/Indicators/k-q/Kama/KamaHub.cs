namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Kaufman's Adaptive Moving Average (KAMA).
/// </summary>
public class KamaHub
    : ChainHub<IReusable, KamaResult>, IKama
{
    private readonly double _scFast;
    private readonly double _scSlow;

    internal KamaHub(
        IChainProvider<IReusable> provider,
        int erPeriods,
        int fastPeriods,
        int slowPeriods) : base(provider)
    {
        Kama.Validate(erPeriods, fastPeriods, slowPeriods);
        ErPeriods = erPeriods;
        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;

        _scFast = 2d / (fastPeriods + 1);
        _scSlow = 2d / (slowPeriods + 1);

        Name = $"KAMA({erPeriods},{fastPeriods},{slowPeriods})";

        ValidateCacheSize(erPeriods + 1, Name);
        KeepPruneBoundary(erPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int ErPeriods { get; }

    /// <inheritdoc/>
    public int FastPeriods { get; }

    /// <inheritdoc/>
    public int SlowPeriods { get; }

    /// <inheritdoc/>
    protected override (KamaResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double er = double.NaN;
        double kama = double.NaN;

        // a prior KAMA means its whole window has values
        if (i + ProviderPrunedCount > ErPeriods - 1
            && !double.IsNaN(item.Value)
            && ResultAt(i - 1).Kama is not null)
        {
            double change = Math.Abs(item.Value - ProviderAt(i - ErPeriods).Value);

            double sumPv = 0;
            for (int p = i - ErPeriods + 1; p <= i; p++)
            {
                sumPv += Math.Abs(ProviderAt(p).Value - ProviderAt(p - 1).Value);
            }

            (er, kama) = Kama.Increment(_scFast, _scSlow, ResultAt(i - 1).Value, item.Value, change, sumPv);
        }

        // without one, re/initialize to the value once the window has no NaN
        else if (i + ProviderPrunedCount >= ErPeriods - 1 && HasFullWindow(i))
        {
            kama = item.Value;
        }

        KamaResult result = new(
            Timestamp: item.Timestamp,
            Er: er.NaN2Null(),
            Kama: kama.NaN2Null());

        return (result, i);
    }

    private bool HasFullWindow(int i)
    {
        for (int p = i; p > i - ErPeriods; p--)
        {
            if (double.IsNaN(ProviderAt(p).Value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"KAMA({ErPeriods},{FastPeriods},{SlowPeriods})");
}

public static partial class Kama
{
    /// <summary>
    /// Creates a KAMA streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="erPeriods">Number of periods for the Efficiency Ratio (ER).</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <returns>A KAMA hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are out of their valid range.</exception>
    public static KamaHub ToKamaHub(
        this IChainProvider<IReusable> chainProvider,
        int erPeriods = 10,
        int fastPeriods = 2,
        int slowPeriods = 30)
        => new(chainProvider, erPeriods, fastPeriods, slowPeriods);
}
