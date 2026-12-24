namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental MFI state shared by the series, the buffer list, and the stream hub.
/// </summary>
internal sealed class MfiState
{
    private readonly int _lookbackPeriods;

    // raw money flow and its direction (1 up, -1 down, 0 flat or first)
    private readonly RollingWindow<(double MoneyFlow, int Direction)> _window;

    private double _prevTruePrice;

    internal MfiState(int lookbackPeriods)
    {
        _lookbackPeriods = lookbackPeriods;
        _window = new(lookbackPeriods);

        Reset();
    }

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="i">Index of the period, which gates the warmup as in the static series.</param>
    /// <param name="high">High price of the period.</param>
    /// <param name="low">Low price of the period.</param>
    /// <param name="close">Close price of the period.</param>
    /// <param name="volume">Volume of the period.</param>
    /// <returns>MFI: 100 when there is only positive money flow, NaN when incalculable.</returns>
    internal double Increment(long i, double high, double low, double close, double volume)
    {
        Push(high, low, close, volume);

        if (i < _lookbackPeriods)
        {
            return double.NaN;
        }

        double sumPosMFs = 0;
        double sumNegMFs = 0;

        foreach ((double mf, int dir) in _window)
        {
            if (dir == 1)
            {
                sumPosMFs += mf;
            }
            else if (dir == -1)
            {
                sumNegMFs += mf;
            }
        }

        if (sumNegMFs == 0)
        {
            return sumPosMFs > 0 ? 100 : double.NaN;
        }

        double mfRatio = sumPosMFs / sumNegMFs;
        return 100 - (100 / (1 + mfRatio));
    }

    /// <inheritdoc cref="Increment(long, double, double, double, double)"/>
    /// <param name="i">Index of the period, which gates the warmup as in the static series.</param>
    /// <param name="bar">Bar for the period.</param>
    internal double Increment(long i, IBar bar)
        => Increment(
            i,
            (double)bar.High,
            (double)bar.Low,
            (double)bar.Close,
            (double)bar.Volume);

    private void Push(double high, double low, double close, double volume)
    {
        double truePrice = (high + low + close) / 3;
        double moneyFlow = truePrice * volume;

        int direction = truePrice > _prevTruePrice ? 1
            : truePrice < _prevTruePrice ? -1
            : 0;

        _window.Add((moneyFlow, direction));
        _prevTruePrice = truePrice;
    }

    /// <summary>
    /// Adds a period to the window without calculating MFI, for rebuilding state.
    /// </summary>
    /// <param name="bar">Bar to add.</param>
    internal void Push(IBar bar)
        => Push((double)bar.High, (double)bar.Low, (double)bar.Close, (double)bar.Volume);

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
    {
        _window.Clear();
        _prevTruePrice = double.NaN;
    }
}
