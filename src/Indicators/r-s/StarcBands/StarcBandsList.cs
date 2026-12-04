namespace FacioQuo.Stock.Indicators;

/// <summary>
/// STARC Bands from incremental bars.
/// </summary>
public class StarcBandsList : BufferList<StarcBandsResult>, IIncrementFromBar, IStarcBands
{
    private readonly SmaList _smaList;
    private readonly AtrList _atrList;

    /// <summary>
    /// Initializes a new instance of the <see cref="StarcBandsList"/> class.
    /// </summary>
    /// <param name="smaPeriods">Number of periods for the Simple Moving Average (SMA).</param>
    /// <param name="multiplier">Multiplier for the Average True Range (ATR).</param>
    /// <param name="atrPeriods">Number of periods for the ATR calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="atrPeriods"/> is invalid.</exception>
    public StarcBandsList(
        int smaPeriods = 5,
        double multiplier = 2,
        int atrPeriods = 10)
    {
        StarcBands.Validate(smaPeriods, multiplier, atrPeriods);
        SmaPeriods = smaPeriods;
        Multiplier = multiplier;
        AtrPeriods = atrPeriods;

        _smaList = new SmaList(smaPeriods);
        _atrList = new AtrList(atrPeriods);

        Name = $"STARCBANDS({smaPeriods}, {multiplier}, {atrPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StarcBandsList"/> class with initial bars.
    /// </summary>
    /// <param name="smaPeriods">Number of periods for the Simple Moving Average (SMA).</param>
    /// <param name="multiplier">Multiplier for the Average True Range (ATR).</param>
    /// <param name="atrPeriods">Number of periods for the ATR calculation.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public StarcBandsList(
        int smaPeriods,
        double multiplier,
        int atrPeriods,
        IReadOnlyList<IBar> bars)
        : this(smaPeriods, multiplier, atrPeriods) => Add(bars);

    /// <inheritdoc />
    public int SmaPeriods { get; init; }

    /// <inheritdoc />
    public double Multiplier { get; init; }

    /// <inheritdoc />
    public int AtrPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        _smaList.Add(bar);
        _atrList.Add(bar);

        AddInternal(StarcBands.ToResult(bar.Timestamp, _smaList[^1].Sma, _atrList[^1].Atr, Multiplier));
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
        _smaList.Clear();
        _atrList.Clear();
    }

    /// <inheritdoc />
    protected override void PruneList()
    {
        // inner lists only need the newest rows; bound them with the outer list
        _smaList.MaxListSize = MaxListSize + 1;
        _atrList.MaxListSize = Math.Max(AtrPeriods + 1, MaxListSize + 1);

        base.PruneList();
    }
}

public static partial class StarcBands
{
    /// <summary>
    /// Creates a buffer list for STARC Bands calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="smaPeriods">Number of periods for the simple moving average</param>
    /// <param name="multiplier">Multiplier for calculation</param>
    /// <param name="atrPeriods">Number of periods for ATR calculation</param>
    public static StarcBandsList ToStarcBandsList(
        this IReadOnlyList<IBar> bars,
        int smaPeriods = 5,
        double multiplier = 2,
        int atrPeriods = 10)
        => new(smaPeriods, multiplier, atrPeriods) { bars };
}
