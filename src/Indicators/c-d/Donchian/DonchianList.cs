namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Donchian Channels from incremental bars.
/// </summary>
public class DonchianList : BufferList<DonchianResult>, IIncrementFromBar
{
    private CircularDoubleBuffer _highBuffer;
    private CircularDoubleBuffer _lowBuffer;

    /// <summary>
    /// Initializes a new instance of the <see cref="DonchianList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public DonchianList(int lookbackPeriods = 20)
    {
        Donchian.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        _highBuffer = new CircularDoubleBuffer(lookbackPeriods);
        _lowBuffer = new CircularDoubleBuffer(lookbackPeriods);

        Name = $"DONCHIAN({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DonchianList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public DonchianList(int lookbackPeriods, IReadOnlyList<IBar> bars)
        : this(lookbackPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        // the channel spans the prior periods, so read it before adding this bar
        AddInternal(_highBuffer.IsFull
            ? Donchian.ToResult(bar.Timestamp, _highBuffer.GetMax(), _lowBuffer.GetMin())
            : new DonchianResult(bar.Timestamp));

        _highBuffer.Add((double)bar.High);
        _lowBuffer.Add((double)bar.Low);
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

    /// <summary>
    /// Clears the list and resets internal buffers so the instance can be reused.
    /// </summary>
    public override void Clear()
    {
        base.Clear();
        _highBuffer.Clear();
        _lowBuffer.Clear();
    }
}

public static partial class Donchian
{
    /// <summary>
    /// Creates a buffer list for Donchian Channels calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static DonchianList ToDonchianList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 20)
        => new(lookbackPeriods) { bars };
}
