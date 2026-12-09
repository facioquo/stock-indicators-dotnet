namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Commodity Channel Index (CCI) from incremental bar values.
/// </summary>
public class CciList : BufferList<CciResult>, IIncrementFromBar, ICci
{
    private readonly RollingWindow<double> _window;

    /// <summary>
    /// Initializes a new instance of the <see cref="CciList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public CciList(int lookbackPeriods)
    {
        Cci.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _window = new RollingWindow<double>(lookbackPeriods);

        Name = $"CCI({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CciList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public CciList(int lookbackPeriods, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        double cci = Cci.Increment(
            _window, LookbackPeriods, (double)bar.High, (double)bar.Low, (double)bar.Close);

        AddInternal(new CciResult(bar.Timestamp, cci.NaN2Null()));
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
        _window.Clear();
    }
}

public static partial class Cci
{
    /// <summary>
    /// Creates a buffer list for Commodity Channel Index (CCI).
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public static CciList ToCciList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 20)
        => new(lookbackPeriods) { bars };
}
