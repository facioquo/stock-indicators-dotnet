namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Chandelier Exit.
/// </summary>
public class ChandelierHub
    : ChainHub<IBar, ChandelierResult>, IChandelier
{
    private CircularDoubleBuffer _highBuffer;
    private CircularDoubleBuffer _lowBuffer;
    private double _prevAtr = double.NaN;

    // ATR after the provider items pruned so far; a rollback replays from it
    private double _boundaryAtr = double.NaN;

    internal ChandelierHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods,
        double multiplier,
        Direction type)
        : base(provider)
    {
        Chandelier.Validate(lookbackPeriods, multiplier);

        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;
        Type = type;

        string typeName = type.ToString().ToUpperInvariant();
        Name = FormattableString.Invariant(
            $"CHEXIT({lookbackPeriods},{multiplier},{typeName})");

        _highBuffer = new CircularDoubleBuffer(lookbackPeriods);
        _lowBuffer = new CircularDoubleBuffer(lookbackPeriods);

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double Multiplier { get; }

    /// <inheritdoc/>
    public Direction Type { get; }

    /// <inheritdoc/>
    protected override (ChandelierResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        _highBuffer.Add((double)item.High);
        _lowBuffer.Add((double)item.Low);

        if (i + ProviderPrunedCount < LookbackPeriods)
        {
            return (new ChandelierResult(item.Timestamp, null), i);
        }

        double atr = NextAtr(i, _prevAtr);
        _prevAtr = atr;

        double? exit = Type switch {
            Direction.Long => _highBuffer.GetMax() - (atr * Multiplier),
            Direction.Short => _lowBuffer.GetMin() + (atr * Multiplier),
            _ => throw new InvalidOperationException($"Unknown direction type: {Type}")
        };

        return (new ChandelierResult(item.Timestamp, exit), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _highBuffer.Clear();
        _lowBuffer.Clear();
        _prevAtr = _boundaryAtr;

        for (int p = restoreIndex + 1 - LookbackPeriods; p <= restoreIndex; p++)
        {
            if (!HasProviderAt(p))
            {
                continue;
            }

            IBar q = ProviderAt(p);
            _highBuffer.Add((double)q.High);
            _lowBuffer.Add((double)q.Low);
        }

        // ATR is path dependent, so it replays from the prune boundary
        for (int p = FirstCalculable(); p <= restoreIndex; p++)
        {
            _prevAtr = NextAtr(p, _prevAtr);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = FirstCalculable(); p < providerCount; p++)
        {
            _boundaryAtr = NextAtr(p, _boundaryAtr);
        }
    }

    // first cache index past the warmup
    private int FirstCalculable()
        => (int)Math.Max(0, LookbackPeriods - ProviderPrunedCount);

    private double NextAtr(int i, double prevAtr)
        => Atr.Increment(LookbackPeriods, ProviderHistory, ProviderHistoryIndex(i), prevAtr);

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
        => string.Create(CultureInfo.InvariantCulture, $"CHANDELIER({LookbackPeriods},{Multiplier},{Type})");
}

public static partial class Chandelier
{
    /// <summary>
    /// Creates a Chandelier Exit streaming hub from a bars provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="multiplier">Multiplier to apply to the ATR.</param>
    /// <param name="type">Type of Chandelier Exit to calculate (Long or Short).</param>
    /// <returns>An instance of <see cref="ChandelierHub"/>.</returns>
    public static ChandelierHub ToChandelierHub(
        this IBarProvider<IBar> barProvider,
        int lookbackPeriods = 22,
        double multiplier = 3,
        Direction type = Direction.Long)
             => new(barProvider, lookbackPeriods, multiplier, type);
}
