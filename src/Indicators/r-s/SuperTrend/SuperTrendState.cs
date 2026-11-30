namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental SuperTrend band state shared by the buffer list and the stream hub.
/// </summary>
internal sealed class SuperTrendState
{
    private readonly int _lookbackPeriods;
    private readonly double _multiplier;

    private bool _isBullish;
    private double _upperBand;
    private double _lowerBand;

    internal SuperTrendState(int lookbackPeriods, double multiplier)
    {
        _lookbackPeriods = lookbackPeriods;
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
    /// <param name="i">Index of the period.</param>
    /// <param name="bar">Current bar.</param>
    /// <param name="prevClose">Close of the prior period.</param>
    /// <param name="atr">ATR of the period.</param>
    /// <returns>The SuperTrend result.</returns>
    internal SuperTrendResult Increment(int i, BarD bar, double prevClose, double atr)
    {
        PrevAtr = atr;

        double mid = (bar.High + bar.Low) / 2;

        if (i == _lookbackPeriods)
        {
            _isBullish = bar.Close >= mid;
        }

        double upperEval = mid + (_multiplier * atr);
        double lowerEval = mid - (_multiplier * atr);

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
        _isBullish = !(bar.Close <= (_isBullish ? _lowerBand : _upperBand));

        decimal? band = DeMath.ToDecimal((_isBullish ? _lowerBand : _upperBand).NaN2Null());

        return _isBullish
            ? new(bar.Timestamp, SuperTrend: band, UpperBand: null, LowerBand: band)
            : new(bar.Timestamp, SuperTrend: band, UpperBand: band, LowerBand: null);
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
