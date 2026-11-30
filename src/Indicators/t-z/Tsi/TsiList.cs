namespace FacioQuo.Stock.Indicators;

/// <summary>
/// True Strength Index (TSI) from incremental reusable values.
/// </summary>
public class TsiList : BufferList<TsiResult>, IIncrementFromChain, ITsi
{
    private readonly double _mult1;
    private readonly double _mult2;
    private readonly double _multS;

    private double _prevValue = double.NaN;
    private double _prevCs1 = double.NaN;
    private double _prevAs1 = double.NaN;
    private double _prevCs2 = double.NaN;
    private double _prevAs2 = double.NaN;
    private double _prevSignal = double.NaN;

    private readonly List<double> _changeHistory;
    private readonly List<double> _absChangeHistory;
    private readonly List<double> _cs1History;
    private readonly List<double> _as1History;
    private readonly List<double> _tsiHistory;

    /// <summary>
    /// Initializes a new instance of the <see cref="TsiList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the lookback calculation.</param>
    /// <param name="smoothPeriods">Number of periods for the smoothing calculation.</param>
    /// <param name="signalPeriods">Number of periods for the signal calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="signalPeriods"/> is invalid.</exception>
    public TsiList(
        int lookbackPeriods = 25,
        int smoothPeriods = 13,
        int signalPeriods = 7)
    {
        Tsi.Validate(lookbackPeriods, smoothPeriods, signalPeriods);

        LookbackPeriods = lookbackPeriods;
        SmoothPeriods = smoothPeriods;
        SignalPeriods = signalPeriods;

        _mult1 = 2d / (lookbackPeriods + 1);
        _mult2 = 2d / (smoothPeriods + 1);
        _multS = 2d / (signalPeriods + 1);

        _changeHistory = [];
        _absChangeHistory = [];
        _cs1History = [];
        _as1History = [];
        _tsiHistory = [];

        Name = $"TSI({lookbackPeriods}, {smoothPeriods}, {signalPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TsiList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the lookback calculation.</param>
    /// <param name="smoothPeriods">Number of periods for the smoothing calculation.</param>
    /// <param name="signalPeriods">Number of periods for the signal calculation.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public TsiList(
        int lookbackPeriods,
        int smoothPeriods,
        int signalPeriods,
        IReadOnlyList<IReusable> values)
        : this(lookbackPeriods, smoothPeriods, signalPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; }

    /// <inheritdoc />
    public int SmoothPeriods { get; }

    /// <inheritdoc />
    public int SignalPeriods { get; }

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        int i = TotalCount;

        // skip first period
        if (i == 0)
        {
            _prevValue = value;
            _changeHistory.Add(double.NaN);
            _absChangeHistory.Add(double.NaN);
            _cs1History.Add(double.NaN);
            _as1History.Add(double.NaN);
            _tsiHistory.Add(double.NaN);
            AddInternal(new TsiResult(timestamp));
            return;
        }

        // price change, NaN when either value is NaN
        double c = value - _prevValue;
        double a = Math.Abs(c);
        _prevValue = value;

        _changeHistory.Add(c);
        _absChangeHistory.Add(a);

        // first smoothing: re/initialize as SMA after warmup or a NaN gap, else EMA
        if (double.IsNaN(_prevCs1) && i >= LookbackPeriods)
        {
            double sumC = 0;
            double sumA = 0;

            for (int p = _changeHistory.Count - LookbackPeriods; p < _changeHistory.Count; p++)
            {
                sumC += _changeHistory[p];
                sumA += _absChangeHistory[p];
            }

            _prevCs1 = sumC / LookbackPeriods;
            _prevAs1 = sumA / LookbackPeriods;
        }
        else
        {
            _prevCs1 = ((c - _prevCs1) * _mult1) + _prevCs1;
            _prevAs1 = ((a - _prevAs1) * _mult1) + _prevAs1;
        }

        _cs1History.Add(_prevCs1);
        _as1History.Add(_prevAs1);

        // second smoothing: the same, over the first smoothing
        if (double.IsNaN(_prevCs2) && i >= SmoothPeriods)
        {
            double sumCs = 0;
            double sumAs = 0;

            for (int p = _cs1History.Count - SmoothPeriods; p < _cs1History.Count; p++)
            {
                sumCs += _cs1History[p];
                sumAs += _as1History[p];
            }

            _prevCs2 = sumCs / SmoothPeriods;
            _prevAs2 = sumAs / SmoothPeriods;
        }
        else
        {
            _prevCs2 = ((_prevCs1 - _prevCs2) * _mult2) + _prevCs2;
            _prevAs2 = ((_prevAs1 - _prevAs2) * _mult2) + _prevAs2;
        }

        // true strength index
        double tsi = _prevAs2 != 0
            ? 100d * (_prevCs2 / _prevAs2)
            : double.NaN;

        // signal line (EMA of TSI)
        double signal;

        if (SignalPeriods > 1)
        {
            if (double.IsNaN(_prevSignal) && i > SignalPeriods)
            {
                // re/initialize as SMA: current TSI first, then prior values, in Series order
                double sum = tsi;
                for (int p = _tsiHistory.Count - SignalPeriods + 1; p < _tsiHistory.Count; p++)
                {
                    sum += _tsiHistory[p];
                }

                signal = sum / SignalPeriods;
            }
            else
            {
                signal = ((tsi - _prevSignal) * _multS) + _prevSignal;
            }
        }
        else
        {
            signal = SignalPeriods == 1
                ? tsi
                : double.NaN;
        }

        _tsiHistory.Add(tsi);
        _prevSignal = signal;

        AddInternal(new TsiResult(
            Timestamp: timestamp,
            Tsi: tsi.NaN2Null(),
            Signal: signal.NaN2Null()));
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
        _changeHistory.Clear();
        _absChangeHistory.Clear();
        _cs1History.Clear();
        _as1History.Clear();
        _tsiHistory.Clear();
        _prevValue = double.NaN;
        _prevCs1 = double.NaN;
        _prevAs1 = double.NaN;
        _prevCs2 = double.NaN;
        _prevAs2 = double.NaN;
        _prevSignal = double.NaN;
    }
    /// <inheritdoc />
    protected override void PruneList()
    {
        int overflow = Count - MaxListSize;

        if (overflow > 0)
        {
            // keep enough history for each seed: changes, first smoothing, and signal
            int minBufferSize = LookbackPeriods + SmoothPeriods + SignalPeriods;
            int removable = Math.Min(overflow, Math.Max(0, _changeHistory.Count - minBufferSize));

            if (removable > 0)
            {
                RemoveStateRange(removable);
            }
        }

        base.PruneList();
    }

    private void RemoveStateRange(int count)
    {
        _changeHistory.RemoveRange(0, count);
        _absChangeHistory.RemoveRange(0, count);
        _cs1History.RemoveRange(0, count);
        _as1History.RemoveRange(0, count);
        _tsiHistory.RemoveRange(0, count);
    }
}

public static partial class Tsi
{
    /// <summary>
    /// Creates a buffer list for True Strength Index (TSI) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="smoothPeriods">Number of periods for smoothing</param>
    /// <param name="signalPeriods">Number of periods for the signal line</param>
    public static TsiList ToTsiList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 25,
        int smoothPeriods = 13,
        int signalPeriods = 7)
        => new(lookbackPeriods, smoothPeriods, signalPeriods) { source };
}
