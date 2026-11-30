namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Simple Moving Average (SMA) with extended analysis from incremental reusable values.
/// </summary>
public class SmaAnalysisList : BufferList<SmaAnalysisResult>, IIncrementFromChain, ISma
{
    private readonly Queue<double> _buffer;
    private readonly int lookbackPeriods;

    /// <summary>
    /// Initializes a new instance of the <see cref="SmaAnalysisList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public SmaAnalysisList(int lookbackPeriods)
    {
        Sma.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        this.lookbackPeriods = lookbackPeriods;
        _buffer = new Queue<double>(lookbackPeriods);

        Name = $"SMAANALYSIS({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SmaAnalysisList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public SmaAnalysisList(int lookbackPeriods, IReadOnlyList<IReusable> values)
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        // advance the rolling window and emit once it is full
        _buffer.Update(lookbackPeriods, value);

        double sma = _buffer.Average(lookbackPeriods);

        if (double.IsNaN(sma))
        {
            AddInternal(new SmaAnalysisResult(Timestamp: timestamp));
            return;
        }

        // analysis metrics over the same rolling window of raw values
        double sumMad = 0;
        double sumMse = 0;
        double sumMape = 0;

        foreach (double val in _buffer)
        {
            double diff = val - sma;
            sumMad += Math.Abs(diff);
            sumMse += diff * diff;
            sumMape += val == 0 ? double.NaN : Math.Abs(diff) / val;
        }

        AddInternal(new SmaAnalysisResult(
            Timestamp: timestamp,
            Sma: sma,
            Mad: (sumMad / lookbackPeriods).NaN2Null(),
            Mse: (sumMse / lookbackPeriods).NaN2Null(),
            Mape: (sumMape / lookbackPeriods).NaN2Null()));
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
        _buffer.Clear();
    }
}

public static partial class SmaAnalysis
{
    /// <summary>
    /// Creates a buffer list for Simple Moving Average (SMA) with extended analysis calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static SmaAnalysisList ToSmaAnalysisList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods)
        => new(lookbackPeriods) { source };
}
