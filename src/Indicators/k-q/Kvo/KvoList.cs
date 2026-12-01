namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Klinger Volume Oscillator (KVO) from incremental bar values.
/// </summary>
public class KvoList : BufferList<KvoResult>, IIncrementFromBar, IKvo
{
    private readonly double _kFast;
    private readonly double _kSlow;
    private readonly double _kSignal;

    private KvoState _state;

    // oscillators that seed the signal, kept here because MaxListSize can prune them from the list
    private readonly List<double> _signalSeed = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="KvoList"/> class.
    /// </summary>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="signalPeriods"/> is invalid.</exception>
    public KvoList(
        int fastPeriods = 34,
        int slowPeriods = 55,
        int signalPeriods = 13)
    {
        Kvo.Validate(fastPeriods, slowPeriods, signalPeriods);
        FastPeriods = fastPeriods;
        SlowPeriods = slowPeriods;
        SignalPeriods = signalPeriods;

        _kFast = 2d / (fastPeriods + 1);
        _kSlow = 2d / (slowPeriods + 1);
        _kSignal = 2d / (signalPeriods + 1);

        Name = $"KVO({fastPeriods}, {slowPeriods}, {signalPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="KvoList"/> class with initial bars.
    /// </summary>
    /// <param name="fastPeriods">Number of periods for the fast EMA.</param>
    /// <param name="slowPeriods">Number of periods for the slow EMA.</param>
    /// <param name="signalPeriods">Number of periods for the signal line.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public KvoList(
        int fastPeriods,
        int slowPeriods,
        int signalPeriods,
        IReadOnlyList<IBar> bars)
        : this(fastPeriods, slowPeriods, signalPeriods) => Add(bars);

    /// <inheritdoc />
    public int FastPeriods { get; init; }

    /// <inheritdoc />
    public int SlowPeriods { get; init; }

    /// <inheritdoc />
    public int SignalPeriods { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        int i = _state.Periods;
        _state = _state.Increment(bar, FastPeriods, SlowPeriods, _kFast, _kSlow);

        double? kvo = null;
        double? sig = null;

        if (i >= SlowPeriods + 1)
        {
            kvo = _state.PrevVfFastEma - _state.PrevVfSlowEma;

            if (i > SlowPeriods + SignalPeriods)
            {
                double prevSignal = this[^1].Signal ?? 0;
                sig = (kvo * _kSignal) + (prevSignal * (1 - _kSignal));
            }
            else if (i == SlowPeriods + SignalPeriods)
            {
                // current value first, then the earlier ones: Series' order, so the sum rounds the same
                double sum = kvo ?? 0;
                foreach (double oscillator in _signalSeed)
                {
                    sum += oscillator;
                }

                sig = sum / SignalPeriods;
                _signalSeed.Clear();
            }
            else
            {
                _signalSeed.Add(kvo ?? 0);
            }
        }

        AddInternal(new KvoResult(
            Timestamp: bar.Timestamp,
            Oscillator: kvo,
            Signal: sig));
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
        _state = default;
        _signalSeed.Clear();
    }
}

public static partial class Kvo
{
    /// <summary>
    /// Creates a buffer list for Klinger Volume Oscillator (KVO) calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="fastPeriods">Number of periods for the fast moving average</param>
    /// <param name="slowPeriods">Number of periods for the slow moving average</param>
    /// <param name="signalPeriods">Number of periods for the signal line</param>
    public static KvoList ToKvoList(
        this IReadOnlyList<IBar> bars,
        int fastPeriods = 34,
        int slowPeriods = 55,
        int signalPeriods = 13)
        => new(fastPeriods, slowPeriods, signalPeriods) { bars };
}
