namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental ATR Trailing Stop band state shared by the buffer list and the stream hub.
/// </summary>
internal sealed class AtrStopState
{
    private readonly double _multiplier;
    private readonly EndType _endType;

    private bool _isBullish;
    private double _upperBand;
    private double _lowerBand;

    internal AtrStopState(double multiplier, EndType endType)
    {
        _multiplier = multiplier;
        _endType = endType;
        Reset();
    }

    /// <summary>
    /// Advances the bands and direction by one period, from <c>lookbackPeriods</c> on.
    /// </summary>
    /// <param name="isFirst">Whether this is the first period evaluated, which sets the direction.</param>
    /// <param name="timestamp">Timestamp of the current bar.</param>
    /// <param name="high">High of the current bar.</param>
    /// <param name="low">Low of the current bar.</param>
    /// <param name="close">Close of the current bar.</param>
    /// <param name="prevClose">Close of the prior period.</param>
    /// <param name="atr">ATR of the period.</param>
    /// <returns>The ATR Trailing Stop result.</returns>
    internal AtrStopResult Increment(
        bool isFirst, DateTime timestamp, double high, double low, double close, double prevClose, double atr)
    {
        Advance(isFirst, high, low, close, prevClose, atr);

        // the lower band (long / sell-to-stop), else the upper band (short / buy-to-stop)
        return _isBullish
            ? new AtrStopResult(
                Timestamp: timestamp,
                AtrStop: _lowerBand,
                BuyStop: null,
                SellStop: _lowerBand,
                Atr: atr)
            : new AtrStopResult(
                Timestamp: timestamp,
                AtrStop: _upperBand,
                BuyStop: _upperBand,
                SellStop: null,
                Atr: atr);
    }

    /// <summary>
    /// Advances the bands and direction by one period without building a result.
    /// </summary>
    /// <param name="isFirst">Whether this is the first period evaluated, which sets the direction.</param>
    /// <param name="high">High of the current bar.</param>
    /// <param name="low">Low of the current bar.</param>
    /// <param name="close">Close of the current bar.</param>
    /// <param name="prevClose">Close of the prior period.</param>
    /// <param name="atr">ATR of the period.</param>
    internal void Advance(bool isFirst, double high, double low, double close, double prevClose, double atr)
    {
        if (isFirst)
        {
            _isBullish = close >= prevClose;
        }

        double upperEval;
        double lowerEval;

        if (_endType == EndType.Close)
        {
            upperEval = close + (_multiplier * atr);
            lowerEval = Atr.BandBelow(close, _multiplier * atr);
        }
        else
        {
            upperEval = high + (_multiplier * atr);
            lowerEval = Atr.BandBelow(low, _multiplier * atr);
        }

        // upper band can only go down, or reverse
        if (upperEval < _upperBand || prevClose > _upperBand)
        {
            _upperBand = upperEval;
        }

        // lower band can only go up, or reverse
        if (lowerEval > _lowerBand || prevClose < _lowerBand)
        {
            _lowerBand = lowerEval;
        }

        // a close at or through the active band reverses to short
        _isBullish = !(close <= (_isBullish ? _lowerBand : _upperBand));
    }

    internal (bool IsBullish, double UpperBand, double LowerBand) Capture()
        => (_isBullish, _upperBand, _lowerBand);

    internal void Restore((bool IsBullish, double UpperBand, double LowerBand) s)
        => (_isBullish, _upperBand, _lowerBand) = s;

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset() => Restore((true, double.MaxValue, double.MinValue));
}
