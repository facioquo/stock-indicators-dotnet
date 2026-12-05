namespace FacioQuo.Stock.Indicators;

/// <summary>
/// MACD (Moving Average Convergence Divergence) from incremental reusable values.
/// </summary>
public class MacdList : BufferList<MacdResult>, IIncrementFromChain, IMacd
{
    private readonly Queue<double> _fastBuffer;
    private readonly Queue<double> _slowBuffer;
    private readonly Queue<double> _macdBuffer;

    private double _lastFastEma = double.NaN;
    private double _lastSlowEma = double.NaN;
    private double _lastSignalEma = double.NaN;

    /// <summary>
    /// Initializes a new instance of the <see cref="MacdList"/> class.
    /// </summary>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="signalPeriods"/> is invalid.</exception>
    public MacdList(
        int fastPeriods = 12,
        int slowPeriods = 26,
        int signalPeriods = 9)
    {
        Macd.Validate(fastPeriods, slowPeriods, signalPeriods);
        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;
        SignalPeriods = signalPeriods;

        FastK = 2d / (fastPeriods + 1);
        SlowK = 2d / (slowPeriods + 1);
        SignalK = 2d / (signalPeriods + 1);

        _fastBuffer = new Queue<double>(fastPeriods);
        _slowBuffer = new Queue<double>(slowPeriods);
        _macdBuffer = new Queue<double>(signalPeriods);

        Name = $"MACD({fastPeriods}, {slowPeriods}, {signalPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MacdList"/> class with initial reusable values.
    /// </summary>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public MacdList(
        int fastPeriods,
        int slowPeriods,
        int signalPeriods,
        IReadOnlyList<IReusable> values)
        : this(fastPeriods, slowPeriods, signalPeriods) => Add(values);

    /// <inheritdoc/>
    public int FastPeriods { get; init; }

    /// <inheritdoc/>
    public int SlowPeriods { get; init; }

    /// <inheritdoc/>
    public int SignalPeriods { get; init; }

    /// <inheritdoc />
    public double FastK { get; private init; }

    /// <inheritdoc />
    public double SlowK { get; private init; }

    /// <inheritdoc />
    public double SignalK { get; private init; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        int i = TotalCount;

        _fastBuffer.Update(FastPeriods, value);
        _slowBuffer.Update(SlowPeriods, value);

        // fast and slow EMA, each re/initialized as SMA after warmup or a NaN gap
        double fastEma = i >= FastPeriods - 1 && double.IsNaN(_lastFastEma)
            ? _fastBuffer.Average(FastPeriods)
            : Ema.Increment(FastK, _lastFastEma, value);

        double slowEma = i >= SlowPeriods - 1 && double.IsNaN(_lastSlowEma)
            ? _slowBuffer.Average(SlowPeriods)
            : Ema.Increment(SlowK, _lastSlowEma, value);

        double macd = fastEma - slowEma;

        // signal EMA of MACD, re/initialized as SMA of the latest MACD values
        double signal;

        if (i >= SignalPeriods + SlowPeriods - 2 && double.IsNaN(_lastSignalEma))
        {
            // sum current then prior values, in the static series order
            double sum = macd;
            int skip = _macdBuffer.Count - (SignalPeriods - 1);

            foreach (double prior in _macdBuffer)
            {
                if (skip-- > 0) { continue; }

                sum += prior;
            }

            signal = sum / SignalPeriods;
        }
        else
        {
            signal = Ema.Increment(SignalK, _lastSignalEma, macd);
        }

        _macdBuffer.Update(SignalPeriods, macd);

        _lastFastEma = fastEma;
        _lastSlowEma = slowEma;
        _lastSignalEma = signal;

        AddInternal(new MacdResult(
            Timestamp: timestamp,
            Macd: macd.NaN2Null(),
            Signal: signal.NaN2Null(),
            Histogram: (macd - signal).NaN2Null(),
            FastEma: fastEma.NaN2Null(),
            SlowEma: slowEma.NaN2Null()));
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
            Add(values[i]);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _fastBuffer.Clear();
        _slowBuffer.Clear();
        _macdBuffer.Clear();
        _lastFastEma = double.NaN;
        _lastSlowEma = double.NaN;
        _lastSignalEma = double.NaN;
    }
}

public static partial class Macd
{
    /// <summary>
    /// Creates a MACD buffer list from reusable values.
    /// </summary>
    /// <param name="source">List of source data.</param>
    /// <param name="fastPeriods">Number of periods for the fast EMA. Default is 12.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA. Default is 26.</param>
    /// <param name="signalPeriods">Number of periods for the signal line. Default is 9.</param>
    /// <returns>A MACD buffer list.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the source list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static MacdList ToMacdList(
        this IReadOnlyList<IReusable> source,
        int fastPeriods = 12,
        int slowPeriods = 26,
        int signalPeriods = 9)
        => new(fastPeriods, slowPeriods, signalPeriods) { source };
}
