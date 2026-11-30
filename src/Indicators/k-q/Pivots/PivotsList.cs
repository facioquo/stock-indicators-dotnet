namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Pivot Points from incremental bars.
/// </summary>
public class PivotsList : BufferList<PivotsResult>, IIncrementFromBar
{
    private readonly List<IBar> _bars;

    private int? _lastHighIndex;
    private decimal? _lastHighValue;
    private int? _lastLowIndex;
    private decimal? _lastLowValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="PivotsList"/> class.
    /// </summary>
    /// <param name="leftSpan">Number of periods to the left of the pivot point.</param>
    /// <param name="rightSpan">Number of periods to the right of the pivot point.</param>
    /// <param name="maxTrendPeriods">Maximum number of periods for trend calculation.</param>
    /// <param name="endType">Type of end point for the pivot calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="endType"/> is invalid.</exception>
    public PivotsList(
        int leftSpan = 2,
        int rightSpan = 2,
        int maxTrendPeriods = 20,
        EndType endType = EndType.HighLow)
    {
        Pivots.Validate(leftSpan, rightSpan, maxTrendPeriods);
        LeftSpan = leftSpan;
        RightSpan = rightSpan;
        MaxTrendPeriods = maxTrendPeriods;
        EndType = endType;
        _bars = [with(leftSpan + rightSpan + 1)];

        Name = $"PIVOTS({leftSpan}, {rightSpan}, {maxTrendPeriods}, {endType})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PivotsList"/> class with initial bars.
    /// </summary>
    /// <param name="leftSpan">Number of periods to the left of the pivot point.</param>
    /// <param name="rightSpan">Number of periods to the right of the pivot point.</param>
    /// <param name="maxTrendPeriods">Maximum number of periods for trend calculation.</param>
    /// <param name="endType">Type of end point for the pivot calculation.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public PivotsList(
        int leftSpan,
        int rightSpan,
        int maxTrendPeriods,
        EndType endType,
        IReadOnlyList<IBar> bars)
        : this(leftSpan, rightSpan, maxTrendPeriods, endType) => Add(bars);

    /// <inheritdoc />
    public int LeftSpan { get; init; }

    /// <inheritdoc />
    public int RightSpan { get; init; }

    /// <inheritdoc />
    public int MaxTrendPeriods { get; init; }

    /// <inheritdoc />
    public EndType EndType { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        // keep only the bars one fractal window needs
        _bars.Add(bar);
        if (_bars.Count > LeftSpan + RightSpan + 1)
        {
            _bars.RemoveAt(0);
        }

        AddInternal(new PivotsResult(
            Timestamp: bar.Timestamp,
            HighPoint: null,
            LowPoint: null,
            HighLine: null,
            LowLine: null,
            HighTrend: null,
            LowTrend: null));

        // decide the bar that now has its full right wing; positions count pruned results
        if (_bars.Count == LeftSpan + RightSpan + 1)
        {
            UpdatePivots(TotalCount - RightSpan - 1);
        }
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
        _bars.Clear();
        _lastHighIndex = null;
        _lastHighValue = null;
        _lastLowIndex = null;
        _lastLowValue = null;
    }

    private void UpdatePivots(int position)
    {
        (decimal? highPoint, decimal? lowPoint) = Fractal.Evaluate(_bars, LeftSpan, LeftSpan, RightSpan, EndType);

        int index = RetainedIndex(position);
        if (index >= 0)
        {
            UpdateInternal(index, this[index] with {
                HighPoint = highPoint,
                LowPoint = lowPoint
            });
        }

        PaintSegment(position, highPoint, ref _lastHighIndex, ref _lastHighValue, isHigh: true);
        PaintSegment(position, lowPoint, ref _lastLowIndex, ref _lastLowValue, isHigh: false);
    }

    /// <summary>
    /// Repaints the trend segment from the last unexpired pivot of one side to the pivot at <paramref name="k"/>, as Series does.
    /// </summary>
    /// <param name="k">Absolute position of the decided bar.</param>
    /// <param name="point">Pivot value at <paramref name="k"/>, or null when it is not a pivot.</param>
    /// <param name="lastIndex">Position of the last pivot of this side.</param>
    /// <param name="lastValue">Value of the last pivot of this side.</param>
    /// <param name="isHigh">Whether to paint the high trend rather than the low.</param>
    private void PaintSegment(int k, decimal? point, ref int? lastIndex, ref decimal? lastValue, bool isHigh)
    {
        if (lastIndex < k - MaxTrendPeriods)
        {
            lastIndex = null;
            lastValue = null;
        }

        if (point is null)
        {
            return;
        }

        if (lastIndex is int j && point != lastValue)
        {
            decimal? prior = lastValue;
            decimal? incr = (point - prior) / (k - j);
            PivotTrend trend = isHigh
                ? point > prior ? PivotTrend.Hh : PivotTrend.Lh
                : point > prior ? PivotTrend.Hl : PivotTrend.Ll;

            int index = RetainedIndex(j);
            if (index >= 0)
            {
                UpdateInternal(index, isHigh
                    ? this[index] with { HighLine = prior }
                    : this[index] with { LowLine = prior });
            }

            for (int t = j + 1; t <= k; t++)
            {
                index = RetainedIndex(t);
                if (index >= 0)
                {
                    decimal? line = point + (incr * (t - k));
                    UpdateInternal(index, isHigh
                        ? this[index] with { HighLine = line, HighTrend = trend }
                        : this[index] with { LowLine = line, LowTrend = trend });
                }
            }
        }

        lastIndex = k;
        lastValue = point;
    }

    /// <summary>
    /// Converts an absolute position, which counts pruned results, to a list index.
    /// </summary>
    /// <param name="position">Absolute position of the result.</param>
    /// <returns>The list index, or -1 when the result was pruned.</returns>
    private int RetainedIndex(int position)
    {
        int index = position - PrunedCount;
        return index >= 0 && index < Count ? index : -1;
    }
}

public static partial class Pivots
{
    /// <summary>
    /// Creates a buffer list for Pivot Points calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="leftSpan">Number of periods to the left of the pivot point.</param>
    /// <param name="rightSpan">Number of periods to the right of the pivot point.</param>
    /// <param name="maxTrendPeriods">Maximum number of periods for trend calculation.</param>
    /// <param name="endType">Type of end point for the pivot calculation.</param>
    /// <returns>A new <see cref="PivotsList"/> instance.</returns>
    public static PivotsList ToPivotsList(
        this IReadOnlyList<IBar> bars,
        int leftSpan = 2,
        int rightSpan = 2,
        int maxTrendPeriods = 20,
        EndType endType = EndType.HighLow)
        => new(leftSpan, rightSpan, maxTrendPeriods, endType) { bars };
}
