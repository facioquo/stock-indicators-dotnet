namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Arnaud Legoux Moving Average (ALMA).
/// </summary>
public class AlmaHub
    : ChainHub<IReusable, AlmaResult>, IAlma
{
    private readonly double[] weights;
    private readonly double normalizationFactor;

    internal AlmaHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods,
        double offset,
        double sigma) : base(provider)
    {
        Alma.Validate(lookbackPeriods, offset, sigma);
        LookbackPeriods = lookbackPeriods;
        Offset = offset;
        Sigma = sigma;
        Name = $"ALMA({lookbackPeriods},{offset},{sigma})";

        (weights, normalizationFactor) = Alma.Weights(lookbackPeriods, offset, sigma);

        ValidateCacheSize(lookbackPeriods, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double Offset { get; }

    /// <inheritdoc/>
    public double Sigma { get; }

    /// <inheritdoc/>
    protected override (AlmaResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double alma = double.NaN;

        if (i >= LookbackPeriods - 1)
        {
            double weightedSum = 0;
            int start = i - LookbackPeriods + 1;

            for (int p = 0; p < LookbackPeriods; p++)
            {
                weightedSum += weights[p] * ProviderCache[start + p].Value;
            }

            alma = weightedSum / normalizationFactor;
        }

        AlmaResult r = new(
            Timestamp: item.Timestamp,
            Alma: alma.NaN2Null());

        return (r, i);
    }

    // reads only the caches, so the cache is the whole state
    /// <inheritdoc/>
    private protected override SnapshotStateKind SnapshotState => SnapshotStateKind.Derived;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ALMA({LookbackPeriods},{Offset},{Sigma})");
}

public static partial class Alma
{
    /// <summary>
    /// Creates an ALMA streaming hub with a chain provider source.
    /// </summary>
    /// <remarks>If providers contain historical data, this hub will fast-forward its cache.</remarks>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="offset">Offset for the ALMA calculation. Default is 0.85.</param>
    /// <param name="sigma">Sigma for the ALMA calculation. Default is 6.</param>
    /// <returns>A chain-sourced instance of <see cref="AlmaHub"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="chainProvider"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static AlmaHub ToAlmaHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 9,
        double offset = 0.85,
        double sigma = 6)
        => new(chainProvider, lookbackPeriods, offset, sigma);
}
