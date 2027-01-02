namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental SuperTrend band state shared by the buffer list and the stream hub.
/// </summary>
internal sealed class SuperTrendState
{
    private readonly double _multiplier;

    private bool _isBullish;
    private double _upperBand;
    private double _lowerBand;

    internal SuperTrendState(double multiplier)
    {
        _multiplier = multiplier;
        Reset();
    }

    /// <summary>
    /// Gets the ATR of the last period, or NaN before the first.
    /// </summary>
    internal double PrevAtr { get; private set; }

    /// <summary>
    /// Advances the bands and direction by one period, from <c>lookbackPeriods</c> on.
    /// </summary>
    /// <param name="timestamp">Timestamp of the current bar.</param>
    /// <param name="high">High of the current bar.</param>
    /// <param name="low">Low of the current bar.</param>
    /// <param name="close">Close of the current bar.</param>
    /// <param name="prevClose">Close of the prior period.</param>
    /// <param name="atr">ATR of the period.</param>
    /// <returns>The SuperTrend result.</returns>
    internal SuperTrendResult Increment(
        DateTime timestamp, double high, double low, double close, double prevClose, double atr)
    {
        Advance(high, low, close, prevClose, atr);

        decimal? band = DeMath.ToDecimal((_isBullish ? _lowerBand : _upperBand).NaN2Null());

        return _isBullish
            ? new(timestamp, SuperTrend: band, UpperBand: null, LowerBand: band)
            : new(timestamp, SuperTrend: band, UpperBand: band, LowerBand: null);
    }

    /// <summary>
    /// Advances the bands and direction by one period without building a result.
    /// </summary>
    /// <param name="high">High of the current bar.</param>
    /// <param name="low">Low of the current bar.</param>
    /// <param name="close">Close of the current bar.</param>
    /// <param name="prevClose">Close of the prior period.</param>
    /// <param name="atr">ATR of the period.</param>
    internal void Advance(double high, double low, double close, double prevClose, double atr)
    {
        bool isFirst = double.IsNaN(PrevAtr);
        PrevAtr = atr;

        double mid = (high + low) / 2;

        if (isFirst)
        {
            _isBullish = close >= mid;
        }

        double upperEval = mid + (_multiplier * atr);
        double lowerEval = Atr.BandBelow(mid, _multiplier * atr);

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

        // written as a negation so a NaN band reads as bullish, as in the series
        _isBullish = !(close <= (_isBullish ? _lowerBand : _upperBand));
    }

    internal (bool IsBullish, double UpperBand, double LowerBand, double PrevAtr) Capture()
        => (_isBullish, _upperBand, _lowerBand, PrevAtr);

    internal void Restore((bool IsBullish, double UpperBand, double LowerBand, double PrevAtr) s)
    {
        _isBullish = s.IsBullish;
        _upperBand = s.UpperBand;
        _lowerBand = s.LowerBand;
        PrevAtr = s.PrevAtr;
    }

    /// <summary>
    /// Returns the state to before the first period.
    /// </summary>
    internal void Reset()
        => Restore((true, double.MaxValue, double.MinValue, double.NaN));
}
