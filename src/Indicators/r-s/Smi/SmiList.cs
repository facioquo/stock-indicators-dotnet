namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Stochastic Momentum Index (SMI) from incremental bars.
/// </summary>
public class SmiList : BufferList<SmiResult>, IIncrementFromBar, ISmi
{
    private readonly SmiState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="SmiList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the lookback window.</param>
    /// <param name="firstSmoothPeriods">Number of periods for the first smoothing.</param>
    /// <param name="secondSmoothPeriods">Number of periods for the second smoothing.</param>
    /// <param name="signalPeriods">Number of periods for the signal line smoothing.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="signalPeriods"/> is invalid.</exception>
    public SmiList(
        int lookbackPeriods = 13,
        int firstSmoothPeriods = 25,
        int secondSmoothPeriods = 2,
        int signalPeriods = 9)
    {
        Smi.Validate(lookbackPeriods, firstSmoothPeriods, secondSmoothPeriods, signalPeriods);
        LookbackPeriods = lookbackPeriods;
        FirstSmoothPeriods = firstSmoothPeriods;
        SecondSmoothPeriods = secondSmoothPeriods;
        SignalPeriods = signalPeriods;

        K1 = 2d / (firstSmoothPeriods + 1);
        K2 = 2d / (secondSmoothPeriods + 1);
        KS = 2d / (signalPeriods + 1);

        _state = new SmiState(lookbackPeriods, K1, K2, KS);

        Name = $"SMI({lookbackPeriods}, {firstSmoothPeriods}, {secondSmoothPeriods}, {signalPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SmiList"/> class with initial bars.
    /// </summary>
    /// <param name="lookbackPeriods">Number of periods for the lookback window.</param>
    /// <param name="firstSmoothPeriods">Number of periods for the first smoothing.</param>
    /// <param name="secondSmoothPeriods">Number of periods for the second smoothing.</param>
    /// <param name="signalPeriods">Number of periods for the signal line smoothing.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public SmiList(
        int lookbackPeriods,
        int firstSmoothPeriods,
        int secondSmoothPeriods,
        int signalPeriods,
        IReadOnlyList<IBar> bars)
        : this(lookbackPeriods, firstSmoothPeriods, secondSmoothPeriods, signalPeriods) => Add(bars);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <inheritdoc />
    public int FirstSmoothPeriods { get; init; }

    /// <inheritdoc />
    public int SecondSmoothPeriods { get; init; }

    /// <inheritdoc />
    public int SignalPeriods { get; init; }

    /// <inheritdoc />
    public double K1 { get; private init; }

    /// <inheritdoc />
    public double K2 { get; private init; }

    /// <inheritdoc />
    public double KS { get; private init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        (double smi, double signal) = _state.Increment(
            (double)bar.High, (double)bar.Low, (double)bar.Close);

        AddInternal(new SmiResult(bar.Timestamp, smi.NaN2Null(), signal.NaN2Null()));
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
        _state.Reset();
    }
}

public static partial class Smi
{
    /// <summary>
    /// Creates a buffer list for Stochastic Momentum Index (SMI) calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="firstSmoothPeriods">Number of periods for first smoothing</param>
    /// <param name="secondSmoothPeriods">Number of periods for second smoothing</param>
    /// <param name="signalPeriods">Number of periods for the signal line</param>
    public static SmiList ToSmiList(
        this IReadOnlyList<IBar> bars,
        int lookbackPeriods = 13,
        int firstSmoothPeriods = 25,
        int secondSmoothPeriods = 2,
        int signalPeriods = 9)
        => new(lookbackPeriods, firstSmoothPeriods, secondSmoothPeriods, signalPeriods) { bars };
}
