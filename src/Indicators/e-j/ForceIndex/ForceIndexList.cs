namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Force Index from incremental bar values.
/// </summary>
public class ForceIndexList : BufferList<ForceIndexResult>, IIncrementFromBar, IForceIndex
{
    private readonly double _k;
    private double _sumRawFi;
    private double _prevFi;
    private double _prevClose;

    /// <summary>
    /// Initializes a new instance of the <see cref="ForceIndexList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods to look back for the calculation. Default is 13.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public ForceIndexList(
        int lookbackPeriods = 13
    )
    {
        ForceIndex.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _k = 2d / (lookbackPeriods + 1);

        Name = $"FORCEINDEX({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ForceIndexList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public ForceIndexList(
        int lookbackPeriods,
        IReadOnlyList<IBar> bars
    )
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        double close = (double)bar.Close;
        double fi = double.NaN;

        if (TotalCount > 0)
        {
            double rawFi = (double)bar.Volume * (close - _prevClose);

            if (TotalCount > LookbackPeriods)
            {
                fi = Ema.Increment(_k, _prevFi, rawFi);
            }
            else
            {
                _sumRawFi += rawFi;

                if (TotalCount == LookbackPeriods)
                {
                    fi = _sumRawFi / LookbackPeriods;
                }
            }
        }

        _prevFi = fi;
        _prevClose = close;

        AddInternal(new ForceIndexResult(
            Timestamp: bar.Timestamp,
            ForceIndex: fi.NaN2Null()));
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
        _sumRawFi = 0;
        _prevFi = double.NaN;
        _prevClose = double.NaN;
    }
}

public static partial class ForceIndex
{
    /// <summary>
    /// Creates a buffer list for Force Index calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static ForceIndexList ToForceIndexList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 13)
        => new(lookbackPeriods) { bars };
}
