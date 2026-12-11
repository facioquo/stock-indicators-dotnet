namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the Volatility Stop using a stream hub.
/// </summary>
public class VolatilityStopHub
    : StreamHub<IBar, VolatilityStopResult>, IVolatilityStop
{
    private readonly VolatilityStopState _state;

    // ATR of the last period
    private double _prevAtr = double.NaN;

    // state and ATR after the provider items pruned so far; a rollback replays from them
    private readonly VolatilityStopState _boundary;
    private double _boundaryAtr = double.NaN;

    internal VolatilityStopHub(
        IBarProvider<IBar> provider,
        int lookbackPeriods,
        double multiplier) : base(provider)
    {
        VolatilityStop.Validate(lookbackPeriods, multiplier);

        LookbackPeriods = lookbackPeriods;
        Multiplier = multiplier;
        _state = new VolatilityStopState(lookbackPeriods, multiplier);
        _boundary = new VolatilityStopState(lookbackPeriods, multiplier);
        Name = $"VOLATILITY-STOP({lookbackPeriods},{multiplier})";

        ValidateCacheSize(lookbackPeriods + 1, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    public double Multiplier { get; }

    /// <inheritdoc/>
    protected override (VolatilityStopResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        bool hadStop = _state.FirstStopFound;
        VolatilityStopResult r = Increment(_state, ref _prevAtr, i);

        if (hadStop || !_state.FirstStopFound)
        {
            return (r, i);
        }

        for (int p = 0; p < Math.Min(i, Cache.Count); p++)
        {
            Cache[p] = Cache[p].Unset();
        }

        return (r.Unset(), i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.CopyFrom(_boundary);
        _prevAtr = _boundaryAtr;

        // the significant close and ATR are path dependent, so they replay from the prune boundary
        VolatilityStopResult[] replayed = new VolatilityStopResult[restoreIndex + 1];
        for (int i = 0; i <= restoreIndex; i++)
        {
            replayed[i] = Increment(_state, ref _prevAtr, i);
        }

        // rows cleared for a first stop that is now gone show their values again
        if (!_state.FirstStopFound)
        {
            for (int i = 0; i <= restoreIndex && i < Cache.Count; i++)
            {
                Cache[i] = replayed[i];
            }
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int i = 0; i < providerCount; i++)
        {
            _ = _boundary.Advance((double)ProviderCache[i].Close, NextAtr(ref _boundaryAtr, i), out _, out _);
        }
    }

    // SAR uses the prior period's ATR, as the series does
    private VolatilityStopResult Increment(VolatilityStopState state, ref double atr, int i)
    {
        IBar bar = ProviderCache[i];
        return state.Increment(bar.Timestamp, (double)bar.Close, NextAtr(ref atr, i));
    }

    // advances the ATR to period i and returns the prior period's
    private double NextAtr(ref double atr, int i)
    {
        double prevAtr = atr;

        if (i + ProviderPrunedCount >= LookbackPeriods)
        {
            atr = Atr.Increment(LookbackPeriods, ProviderHistory, ProviderHistoryIndex(i), atr);
        }

        return prevAtr;
    }

    // the ATR and state at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
    {
        writer.Write(_boundaryAtr);
        _boundary.Write(writer);
    }

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
    {
        double boundaryAtr = reader.ReadDouble();
        Action applyState = _boundary.Read(reader);

        return () => {
            _boundaryAtr = boundaryAtr;
            applyState();
        };
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"VOLATILITY-STOP({LookbackPeriods},{Multiplier})");
}

public static partial class VolatilityStop
{
    /// <summary>
    /// Creates a Volatility Stop hub.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Number of lookback periods.</param>
    /// <param name="multiplier">Multiplier used to scale ATR for SAR.</param>
    /// <returns>An instance of <see cref="VolatilityStopHub"/>.</returns>
    public static VolatilityStopHub ToVolatilityStopHub(
       this IBarProvider<IBar> barProvider,
       int lookbackPeriods = 7,
       double multiplier = 3)
           => new(barProvider, lookbackPeriods, multiplier);
}
