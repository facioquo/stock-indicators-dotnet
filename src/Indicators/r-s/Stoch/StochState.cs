namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Stochastic Oscillator state shared by the series, buffer list,
/// and stream hub. A NaN anywhere in the lookback window, or a window without a range, voids that period.
/// </summary>
internal sealed class StochState
{
    private readonly int _lookbackPeriods;
    private readonly int _signalPeriods;
    private readonly int _smoothPeriods;
    private readonly MaType _movingAverageType;

    // highs and lows in their own windows keep each scan to plain doubles;
    // a bar with any NaN price stores a NaN high, so the scan checks one value
    private readonly RollingWindow<double> _highs;
    private readonly RollingWindow<double> _lows;
    private readonly RollingWindow<double> _rawKs;
    private readonly RollingWindow<double> _smoothKs;

    private double _prevSmoothK;
    private double _prevSignal;

    internal StochState(
        int lookbackPeriods,
        int signalPeriods,
        int smoothPeriods,
        MaType movingAverageType)
    {
        _lookbackPeriods = lookbackPeriods;
        _signalPeriods = signalPeriods;
        _smoothPeriods = smoothPeriods;
        _movingAverageType = movingAverageType;

        _highs = new(lookbackPeriods);
        _lows = new(lookbackPeriods);
        _rawKs = new(smoothPeriods);
        _smoothKs = new(signalPeriods);

        Reset();
    }

    /// <summary>
    /// Gets the number of periods the state has taken in.
    /// </summary>
    internal int Periods { get; private set; }

    /// <summary>
    /// Gets the raw %K of the latest period, NaN while incalculable.
    /// </summary>
    internal double RawK { get; private set; } = double.NaN;

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <returns>Oscillator (%K) and signal (%D), each NaN while incalculable.</returns>
    internal (double oscillator, double signal) Increment(double high, double low, double close)
    {
        // the period count, not a cache index, gates each warmup, since a pruned cache stops growing
        int i = Periods++;

        AddBar(high, low, close);

        double rawK = _highs.Count == _lookbackPeriods
            ? CalculateRawK(close)
            : double.NaN;

        RawK = rawK;

        double smoothK;
        if (_smoothPeriods <= 1)
        {
            smoothK = rawK;
        }
        else
        {
            // buffer every value, NaN included, so a window holding a NaN yields NaN
            _rawKs.Add(rawK);
            smoothK = i >= _smoothPeriods
                ? Smooth(_rawKs, _smoothPeriods, rawK, ref _prevSmoothK)
                : double.NaN;
        }

        double signal;
        if (_signalPeriods <= 1)
        {
            signal = smoothK;
        }
        else
        {
            _smoothKs.Add(smoothK);
            signal = i >= _signalPeriods
                ? Smooth(_smoothKs, _signalPeriods, smoothK, ref _prevSignal)
                : double.NaN;
        }

        return (smoothK, signal);
    }

    /// <summary>
    /// Sets the prior smoothed oscillator and signal, which carry SMMA smoothing
    /// into the next period, so a hub can replay a truncated window.
    /// </summary>
    /// <param name="oscillator">Oscillator of the prior period.</param>
    /// <param name="signal">Signal of the prior period.</param>
    internal void SetPrior(double oscillator, double signal)
    {
        _prevSmoothK = oscillator;
        _prevSignal = signal;
    }

    /// <summary>
    /// Takes in a period whose raw %K and smoothed oscillator are already known,
    /// so a hub can rebuild its windows without reading bars it has pruned.
    /// Call <see cref="SetPrior(double, double)"/> after the last one.
    /// </summary>
    /// <param name="periods">Number of periods taken in through this one.</param>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <param name="close">Close price.</param>
    /// <param name="rawK">Raw %K of the period.</param>
    /// <param name="oscillator">Smoothed oscillator (%K) of the period.</param>
    internal void Restore(int periods, double high, double low, double close, double rawK, double oscillator)
    {
        AddBar(high, low, close);

        if (_smoothPeriods > 1)
        {
            _rawKs.Add(rawK);
        }

        if (_signalPeriods > 1)
        {
            _smoothKs.Add(oscillator);
        }

        Periods = periods;
        RawK = rawK;
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    /// <param name="periods">Number of periods already taken in, when a replay starts past the first.</param>
    internal void Reset(int periods = 0)
    {
        _highs.Clear();
        _lows.Clear();
        _rawKs.Clear();
        _smoothKs.Clear();
        _prevSmoothK = double.NaN;
        _prevSignal = double.NaN;
        Periods = periods;
        RawK = double.NaN;
    }

    private void AddBar(double high, double low, double close)
    {
        _highs.Add(double.IsNaN(low) || double.IsNaN(close) ? double.NaN : high);
        _lows.Add(low);
    }

    private double CalculateRawK(double close)
    {
        double highHigh = double.MinValue;
        double lowLow = double.MaxValue;

        ReadOnlySpan<double> highs = _highs.Span;
        ReadOnlySpan<double> lows = _lows.Span[..highs.Length];

        for (int i = 0; i < highs.Length; i++)
        {
            double high = highs[i];

            if (double.IsNaN(high))
            {
                return double.NaN;
            }

            if (high > highHigh)
            {
                highHigh = high;
            }

            double low = lows[i];

            if (low < lowLow)
            {
                lowLow = low;
            }
        }

        // exact boundaries avoid floating-point error at 0 and 100
        return highHigh == lowLow ? double.NaN
            : close >= highHigh ? 100d
            : close <= lowLow ? 0d
            : 100d * (close - lowLow) / (highHigh - lowLow);
    }

    private double Smooth(RollingWindow<double> window, int periods, double value, ref double prev)
    {
        if (_movingAverageType == MaType.SMA)
        {
            return window.Count == periods ? Sum(window) / periods : double.NaN;
        }

        // SMMA re/initializes as an SMA at the start or after a NaN
        if (double.IsNaN(prev) && window.Count == periods)
        {
            prev = Sum(window) / periods;
            return prev;
        }

        if (double.IsNaN(prev))
        {
            return double.NaN;
        }

        prev = Smma.Increment(periods, prev, value);
        return prev;
    }

    private static double Sum(RollingWindow<double> window)
    {
        double sum = 0;
        foreach (double value in window)
        {
            sum += value;
        }

        return sum;
    }
}
