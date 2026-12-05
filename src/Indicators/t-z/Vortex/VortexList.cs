namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Vortex indicator from incremental bars.
/// </summary>
public class VortexList : BufferList<VortexResult>, IIncrementFromBar
{
    private readonly VortexState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="VortexList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public VortexList(int lookbackPeriods = 14)
    {
        Vortex.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _state = new VortexState(lookbackPeriods);

        Name = $"VORTEX({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="VortexList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public VortexList(int lookbackPeriods, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        (double pvi, double nvi) = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        AddInternal(new VortexResult(bar.Timestamp, pvi.NaN2Null(), nvi.NaN2Null()));
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);

        for (int i = 0; i < bars.Count; i++)
        {
            Add(bars[i]);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _state.Reset();
    }
}

public static partial class Vortex
{
    /// <summary>
    /// Creates a buffer list for Vortex calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static VortexList ToVortexList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => new(lookbackPeriods) { bars };
}
