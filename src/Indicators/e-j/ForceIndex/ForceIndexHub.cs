namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides streaming hub for Force Index calculations.
/// </summary>
public class ForceIndexHub
    : ChainHub<IBar, ForceIndexResult>, IForceIndex
{
    private readonly double _k;

    internal ForceIndexHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods) : base(provider)
    {
        ForceIndex.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _k = 2d / (lookbackPeriods + 1);
        Name = $"FORCE({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public override string ToString() => Name;

    /// <inheritdoc />
    protected override (ForceIndexResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double fi = double.NaN;

        if (i + ProviderPrunedCount >= LookbackPeriods)
        {
            if (ResultAt(i - 1).ForceIndex is double prevFi)
            {
                fi = Ema.Increment(_k, prevFi, RawForceIndex(i));
            }
            else
            {
                // (re)initialize as the average raw Force Index of the lookback window
                double sum = 0;
                for (int p = i - LookbackPeriods + 1; p <= i; p++)
                {
                    sum += RawForceIndex(p);
                }

                fi = sum / LookbackPeriods;
            }
        }

        ForceIndexResult result = new(
            Timestamp: item.Timestamp,
            ForceIndex: fi.NaN2Null());

        return (result, i);
    }

    private double RawForceIndex(int i)
        => (double)ProviderAt(i).Volume
         * ((double)ProviderAt(i).Close - (double)ProviderAt(i - 1).Close);

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"FORCE({LookbackPeriods})");
}

public static partial class ForceIndex
{
    /// <summary>
    /// Converts the bar provider to a Force Index hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>A Force Index hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static ForceIndexHub ToForceIndexHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 13)
    {
        ArgumentNullException.ThrowIfNull(barProvider);
        return new(barProvider, lookbackPeriods);
    }
}
