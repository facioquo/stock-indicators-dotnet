using System.Globalization;

namespace FacioQuo.Stock.Indicators;

#pragma warning disable IDE0072 // Missing cases in switch statement

/// <summary>
/// Moving Average Envelopes from incremental reusable values.
/// </summary>
public class MaEnvelopesList : BufferList<MaEnvelopeResult>, IIncrementFromChain
{
    private readonly IReadOnlyList<IReusable> _maList;
    private readonly Action<DateTime, double> _addMa;
    private readonly Action _clearMa;
    private readonly Action<int> _resizeMa;
    private readonly double _offsetRatio;

    /// <summary>
    /// Initializes a new instance of the <see cref="MaEnvelopesList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the moving average.</param>
    /// <param name="percentOffset">Percentage offset for the envelopes.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="movingAverageType"/> is invalid.</exception>
    public MaEnvelopesList(
        int lookbackPeriods,
        double percentOffset = 2.5,
        MaType movingAverageType = MaType.SMA)
    {
        MaEnvelopes.Validate(percentOffset);
        LookbackPeriods = lookbackPeriods;
        PercentOffset = percentOffset;
        MovingAverageType = movingAverageType;

        _offsetRatio = percentOffset / 100d;

        (_maList, _addMa, _clearMa, _resizeMa) = movingAverageType switch {
            MaType.ALMA => Centerline(new AlmaList(lookbackPeriods, MaEnvelopes.AlmaOffset, MaEnvelopes.AlmaSigma)),
            MaType.DEMA => Centerline(new DemaList(lookbackPeriods)),
            MaType.EMA => Centerline(new EmaList(lookbackPeriods)),
            MaType.EPMA => Centerline(new EpmaList(lookbackPeriods)),
            MaType.HMA => Centerline(new HmaList(lookbackPeriods)),
            MaType.SMA => Centerline(new SmaList(lookbackPeriods)),
            MaType.SMMA => Centerline(new SmmaList(lookbackPeriods)),
            MaType.TEMA => Centerline(new TemaList(lookbackPeriods)),
            MaType.WMA => Centerline(new WmaList(lookbackPeriods)),

            _ => throw new ArgumentOutOfRangeException(
                    nameof(movingAverageType), movingAverageType,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Moving Average Envelopes does not support {0}.",
                        Enum.GetName(movingAverageType)))
        };

        Name = $"MAENVELOPES({lookbackPeriods}, {percentOffset}, {movingAverageType})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MaEnvelopesList"/> class with initial values.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the moving average.</param>
    /// <param name="percentOffset">Percentage offset for the envelopes.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public MaEnvelopesList(
        int lookbackPeriods,
        double percentOffset,
        MaType movingAverageType,
        IReadOnlyList<IReusable> values)
        : this(lookbackPeriods, percentOffset, movingAverageType) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public double PercentOffset { get; init; }

    /// <inheritdoc />
    public MaType MovingAverageType { get; init; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _addMa(timestamp, value);

        AddInternal(MaEnvelopes.Increment(
            timestamp, _maList[_maList.Count - 1].Value, _offsetRatio));
    }

    /// <inheritdoc />
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Add(value.Timestamp, value.Value);
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IReusable> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        for (int i = 0; i < values.Count; i++)
        {
            Add(values[i].Timestamp, values[i].Value);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _clearMa();
    }

    /// <inheritdoc />
    protected override void PruneList()
    {
        // the inner MA list keeps its lookback plus the newest rows of the outer list
        _resizeMa(Math.Max(LookbackPeriods + 1, MaxListSize + 1));

        base.PruneList();
    }

    private static (IReadOnlyList<IReusable>, Action<DateTime, double>, Action, Action<int>)
        Centerline<TResult>(BufferList<TResult> list)
        where TResult : class, IReusable
        => (list, ((IIncrementFromChain)list).Add, list.Clear, size => list.MaxListSize = size);
}

public static partial class MaEnvelopes
{
    /// <summary>
    /// Creates a buffer list for Moving Average Envelopes calculations.
    /// </summary>
    /// <param name="source">Source list of reusable values.</param>
    /// <param name="lookbackPeriods">Number of periods for the moving average.</param>
    /// <param name="percentOffset">Percentage offset for the envelopes.</param>
    /// <param name="movingAverageType">Type of moving average to use.</param>
    /// <returns>A new <see cref="MaEnvelopesList"/> instance.</returns>
    public static MaEnvelopesList ToMaEnvelopesList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods,
        double percentOffset = 2.5,
        MaType movingAverageType = MaType.SMA)
        => new(lookbackPeriods, percentOffset, movingAverageType) { source };
}
