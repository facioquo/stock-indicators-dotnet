namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Alligator.
/// </summary>
public class AlligatorHub
   : StreamHub<IReusable, AlligatorResult>, IAlligator
{
    private double _prevJaw = double.NaN;
    private double _prevTeeth = double.NaN;
    private double _prevLips = double.NaN;

    internal AlligatorHub(
        IChainProvider<IReusable> provider,
        int jawPeriods, int jawOffset,
        int teethPeriods, int teethOffset,
        int lipsPeriods, int lipsOffset)
        : base(provider)
    {
        Alligator.Validate(
            jawPeriods, jawOffset,
            teethPeriods, teethOffset,
            lipsPeriods, lipsOffset);

        JawPeriods = jawPeriods;
        JawOffset = jawOffset;
        TeethPeriods = teethPeriods;
        TeethOffset = teethOffset;
        LipsPeriods = lipsPeriods;
        LipsOffset = lipsOffset;

        Name = $"ALLIGATOR({jawPeriods},{jawOffset},{teethPeriods},{teethOffset},{lipsPeriods},{lipsOffset})";

        // Validate guarantees the jaw has the longest warmup
        ValidateCacheSize(jawPeriods + jawOffset, Name);
        KeepPruneBoundary(Math.Max(jawPeriods + jawOffset, Math.Max(teethPeriods + teethOffset, lipsPeriods + lipsOffset)));

        Reinitialize();
    }

    /// <inheritdoc/>
    public int JawPeriods { get; }

    /// <inheritdoc/>
    public int JawOffset { get; }

    /// <inheritdoc/>
    public int TeethPeriods { get; }

    /// <inheritdoc/>
    public int TeethOffset { get; }

    /// <inheritdoc/>
    public int LipsPeriods { get; }

    /// <inheritdoc/>
    public int LipsOffset { get; }

    /// <inheritdoc/>
    protected override (AlligatorResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        AlligatorResult r = new(
            item.Timestamp,
            Line(i, JawPeriods, JawOffset, ref _prevJaw).NaN2Null(),
            Line(i, TeethPeriods, TeethOffset, ref _prevTeeth).NaN2Null(),
            Line(i, LipsPeriods, LipsOffset, ref _prevLips).NaN2Null());

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        AlligatorResult? prior = HasResultAt(restoreIndex) ? ResultAt(restoreIndex) : null;

        _prevJaw = prior?.Jaw ?? double.NaN;
        _prevTeeth = prior?.Teeth ?? double.NaN;
        _prevLips = prior?.Lips ?? double.NaN;
    }

    /// <summary>
    /// Advances one line: an SMMA of the value <paramref name="offset"/> periods back,
    /// seeded as an SMA at the start or after a NaN gap.
    /// </summary>
    /// <param name="i">Provider index of the current period.</param>
    /// <param name="periods">Smoothing periods for the line.</param>
    /// <param name="offset">Offset periods for the line.</param>
    /// <param name="prior">Prior line value, updated in place.</param>
    /// <returns>The line value, or NaN while incalculable.</returns>
    private double Line(int i, int periods, int offset, ref double prior)
    {
        if (i + ProviderPrunedCount < periods + offset - 1)
        {
            return double.NaN;
        }

        if (double.IsNaN(prior))
        {
            double sum = 0;
            for (int p = i - periods - offset + 1; p <= i - offset; p++)
            {
                sum += ProviderAt(p).Hl2OrValue();
            }

            prior = sum / periods;
        }
        else
        {
            double newVal = ProviderAt(i - offset).Hl2OrValue();
            prior = ((prior * (periods - 1)) + newVal) / periods;
        }

        return prior;
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"ALLIGATOR({JawPeriods},{JawOffset},{TeethPeriods},{TeethOffset},{LipsPeriods},{LipsOffset})");
}

public static partial class Alligator
{
    /// <summary>
    /// Converts a chain provider to an Alligator hub.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="jawPeriods">Number of periods for the jaw.</param>
    /// <param name="jawOffset">Offset for the jaw.</param>
    /// <param name="teethPeriods">Number of periods for the teeth.</param>
    /// <param name="teethOffset">Offset for the teeth.</param>
    /// <param name="lipsPeriods">Number of periods for the lips.</param>
    /// <param name="lipsOffset">Offset for the lips.</param>
    /// <returns>An Alligator hub.</returns>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static AlligatorHub ToAlligatorHub(
        this IChainProvider<IReusable> chainProvider,
        int jawPeriods = 13,
        int jawOffset = 8,
        int teethPeriods = 8,
        int teethOffset = 5,
        int lipsPeriods = 5,
        int lipsOffset = 3) => new(
            chainProvider,
            jawPeriods,
            jawOffset,
            teethPeriods,
            teethOffset,
            lipsPeriods,
            lipsOffset);
}
