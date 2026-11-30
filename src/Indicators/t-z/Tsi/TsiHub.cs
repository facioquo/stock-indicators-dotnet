namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides methods for calculating the True Strength Index (TSI) indicator.
/// </summary>
public class TsiHub
    : ChainHub<IReusable, TsiResult>, ITsi
{
    private readonly double mult1;  // smoothing constant for first EMA (lookbackPeriods)
    private readonly double mult2;  // smoothing constant for second EMA (smoothPeriods)
    private readonly double multS;  // smoothing constant for signal EMA (signalPeriods)

    // State variables for incremental calculation
    private bool _isFirstPeriod;
    private double _prevValue;
    private double _prevCs1;
    private double _prevAs1;
    private double _prevCs2;
    private double _prevAs2;
    private double _prevSignal;

    // last SmoothPeriods values of the first smoothing, to seed the second
    private readonly List<double> _cs1History;
    private readonly List<double> _as1History;

    internal TsiHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods,
        int smoothPeriods,
        int signalPeriods) : base(provider)
    {
        Tsi.Validate(lookbackPeriods, smoothPeriods, signalPeriods);
        LookbackPeriods = lookbackPeriods;
        SmoothPeriods = smoothPeriods;
        SignalPeriods = signalPeriods;

        mult1 = 2d / (lookbackPeriods + 1);
        mult2 = 2d / (smoothPeriods + 1);
        multS = 2d / (signalPeriods + 1);

        Name = $"TSI({lookbackPeriods},{smoothPeriods},{signalPeriods})";

        _isFirstPeriod = true;
        _prevValue = double.NaN;
        _prevCs1 = double.NaN;
        _prevAs1 = double.NaN;
        _prevCs2 = double.NaN;
        _prevAs2 = double.NaN;
        _prevSignal = double.NaN;

        _cs1History = [];
        _as1History = [];

        // Validate cache size for warmup requirements
        // First valid TSI signal at lookbackPeriods + smoothPeriods + signalPeriods - 1
        // due to sequential EMA of EMA (cs1 then cs2) followed by signal EMA.
        int requiredWarmup = lookbackPeriods + smoothPeriods + signalPeriods - 1;
        ValidateCacheSize(requiredWarmup, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc/>
    public int SmoothPeriods { get; init; }

    /// <inheritdoc/>
    public int SignalPeriods { get; init; }
    /// <inheritdoc/>
    protected override (TsiResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        // first period has no price change
        if (_isFirstPeriod)
        {
            _ = Increment(i, item.Value);
            return (new TsiResult(item.Timestamp), i);
        }

        double tsi = Increment(i, item.Value);
        double signal = CalculateSignal(i, tsi);

        // Candidate result
        TsiResult r = new(
            Timestamp: item.Timestamp,
            Tsi: tsi.NaN2Null(),
            Signal: signal.NaN2Null());

        return (r, i);
    }

    /// <summary>
    /// Advances both smoothings by one period. Each re-initializes as an SMA
    /// after warmup or a NaN gap, as in the static series, and is an EMA otherwise.
    /// </summary>
    /// <param name="i">Index of the period in the provider cache.</param>
    /// <param name="currentValue">Value for the period.</param>
    /// <returns>The TSI value, or NaN while incalculable.</returns>
    private double Increment(int i, double currentValue)
    {
        if (_isFirstPeriod)
        {
            _prevValue = currentValue;
            _isFirstPeriod = false;
            _cs1History.Add(double.NaN);
            _as1History.Add(double.NaN);
            return double.NaN;
        }

        // price change, NaN when either value is NaN
        double change = currentValue - _prevValue;
        double absChange = Math.Abs(change);
        _prevValue = currentValue;

        // first smoothing (EMA of price change)
        if (double.IsNaN(_prevCs1) && i >= LookbackPeriods)
        {
            double sumC = 0;
            double sumA = 0;

            for (int p = i - LookbackPeriods + 1; p <= i; p++)
            {
                double pChange = ProviderCache[p].Value - ProviderCache[p - 1].Value;
                sumC += pChange;
                sumA += Math.Abs(pChange);
            }

            _prevCs1 = sumC / LookbackPeriods;
            _prevAs1 = sumA / LookbackPeriods;
        }
        else
        {
            _prevCs1 = ((change - _prevCs1) * mult1) + _prevCs1;
            _prevAs1 = ((absChange - _prevAs1) * mult1) + _prevAs1;
        }

        // keep only the window the second smoothing seeds from, so cache pruning can't misalign it
        if (_cs1History.Count == SmoothPeriods)
        {
            _cs1History.RemoveAt(0);
            _as1History.RemoveAt(0);
        }

        _cs1History.Add(_prevCs1);
        _as1History.Add(_prevAs1);

        // second smoothing (EMA of first EMA)
        if (double.IsNaN(_prevCs2) && i >= SmoothPeriods)
        {
            double sumCs = 0;
            double sumAs = 0;

            for (int p = 0; p < SmoothPeriods; p++)
            {
                sumCs += _cs1History[p];
                sumAs += _as1History[p];
            }

            _prevCs2 = sumCs / SmoothPeriods;
            _prevAs2 = sumAs / SmoothPeriods;
        }
        else
        {
            _prevCs2 = ((_prevCs1 - _prevCs2) * mult2) + _prevCs2;
            _prevAs2 = ((_prevAs1 - _prevAs2) * mult2) + _prevAs2;
        }

        return _prevAs2 != 0
            ? 100d * (_prevCs2 / _prevAs2)
            : double.NaN;
    }

    private double CalculateSignal(int index, double tsi)
    {
        if (SignalPeriods == 1)
        {
            return tsi;
        }

        if (SignalPeriods < 1)
        {
            return double.NaN;
        }

        // re/initialize signal as SMA: current TSI first, then prior values, in Series order
        if (double.IsNaN(_prevSignal) && index > SignalPeriods)
        {
            double sum = tsi;
            for (int p = index - SignalPeriods + 1; p < index; p++)
            {
                sum += Cache[p].Tsi.Null2NaN();
            }

            _prevSignal = sum / SignalPeriods;
        }

        // normal signal, NaN across a gap
        else
        {
            _prevSignal = ((tsi - _prevSignal) * multS) + _prevSignal;
        }

        return _prevSignal;
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        // Reset all state
        _isFirstPeriod = true;
        _prevValue = double.NaN;
        _prevCs1 = double.NaN;
        _prevAs1 = double.NaN;
        _prevCs2 = double.NaN;
        _prevAs2 = double.NaN;
        _prevSignal = double.NaN;

        _cs1History.Clear();
        _as1History.Clear();

        if (restoreIndex < 0)
        {
            return;
        }

        // replay the same steps as ToIndicator
        _ = Increment(0, ProviderCache[0].Value);

        for (int i = 1; i <= restoreIndex; i++)
        {
            _ = CalculateSignal(i, Increment(i, ProviderCache[i].Value));
        }
    }
}

public static partial class Tsi
{
    /// <summary>
    /// Creates a TSI streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Number of periods for the lookback calculation.</param>
    /// <param name="smoothPeriods">Number of periods for the smoothing calculation.</param>
    /// <param name="signalPeriods">Number of periods for the signal calculation.</param>
    /// <returns>A TSI hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static TsiHub ToTsiHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 25,
        int smoothPeriods = 13,
        int signalPeriods = 7)
        => new(chainProvider, lookbackPeriods, smoothPeriods, signalPeriods);
}
