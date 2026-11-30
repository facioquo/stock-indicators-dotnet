namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Average Directional Index (ADX) from incremental bars.
/// </summary>
public class AdxList : BufferList<AdxResult>, IIncrementFromBar, IAdx
{
    private readonly AdxState _state;

    // ADX of the last LookbackPeriods periods, for ADXR
    private readonly Queue<double> _priorAdx;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdxList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public AdxList(int lookbackPeriods)
    {
        Adx.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _state = new AdxState(lookbackPeriods);
        _priorAdx = new Queue<double>(lookbackPeriods);

        Name = $"ADX({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AdxList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public AdxList(int lookbackPeriods, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; private init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        (double Pdi, double Mdi, double Dx, double Adx)? step = _state.Increment(
            TotalCount, (double)bar.High, (double)bar.Low, (double)bar.Close);

        double priorAdx = _priorAdx.Count == LookbackPeriods
            ? _priorAdx.Peek()
            : double.NaN;

        _priorAdx.Update(LookbackPeriods, step?.Adx ?? double.NaN);

        AddInternal(Adx.ToResult(bar.Timestamp, step, priorAdx));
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
        _priorAdx.Clear();
    }
}

public static partial class Adx
{
    /// <summary>
    /// Creates a buffer list for Average Directional Index (ADX) calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An initialized <see cref="AdxList" />.</returns>
    public static AdxList ToAdxList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 14)
        => new(lookbackPeriods) { bars };
}
