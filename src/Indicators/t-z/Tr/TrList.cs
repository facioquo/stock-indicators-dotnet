namespace FacioQuo.Stock.Indicators;

/// <summary>
/// True Range (TR) from incremental bars.
/// </summary>
public class TrList : BufferList<TrResult>, IIncrementFromBar
{
    private double _prevClose = double.NaN;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrList"/> class.
    /// </summary>
    public TrList()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TrList"/> class with initial bars.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public TrList(IReadOnlyList<IBar> bars)
        : this() => Add(bars);

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        AddInternal(new TrResult(
            bar.Timestamp,
            TotalCount == 0 ? null : Tr.Increment((double)bar.High, (double)bar.Low, _prevClose)));

        _prevClose = (double)bar.Close;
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
        _prevClose = double.NaN;
    }
}

public static partial class Tr
{
    /// <summary>
    /// Creates a buffer list for True Range calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public static TrList ToTrList(
        this IReadOnlyList<IBar> bars)
        => new() { bars };
}
