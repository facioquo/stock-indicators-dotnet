namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental state shared by every style of the Hammer and Inverted Hammer
/// candlestick patterns. The trend is an EMA of the close that initializes as
/// an SMA, as in the EMA static series.
/// </summary>
internal sealed class HammerState
{
    private readonly bool _inverted;
    private readonly decimal _minWickRatio;
    private readonly decimal _maxOppositeWickFraction;
    private readonly int _trendPeriods;
    private readonly double _k;

    // closes that seed the trend
    private readonly RollingWindow<double> _closes;

    // EMA of the close through the prior bar
    private double _trend;

    internal HammerState(
        double minWickRatio,
        double maxOppositeWickPercent,
        int trendPeriods,
        bool inverted)
    {
        _inverted = inverted;
        _minWickRatio = DeMath.ToDecimal(minWickRatio);
        _maxOppositeWickFraction = DeMath.ToDecimal(maxOppositeWickPercent) / 100;
        _trendPeriods = trendPeriods;
        _k = 2d / (trendPeriods + 1);

        _closes = new(trendPeriods);

        Reset();
    }

    /// <summary>
    /// Evaluates one bar, then advances the trend through it.
    /// </summary>
    /// <param name="bar">Bar to evaluate.</param>
    /// <param name="prior">Result for the bar before it, if any.</param>
    /// <returns>The candle result for the bar.</returns>
    internal CandleResult Increment(IBar bar, CandleResult? prior)
    {
        CandleProperties candle = bar.ToCandle();
        Match match = ToMatch(candle, prior);

        Add((double)bar.Close);

        return new CandleResult(
            timestamp: bar.Timestamp,
            candle: candle,
            match: match,
            price: match == Match.None ? null : bar.Close);
    }

    /// <summary>
    /// Advances the trend through one bar, without evaluating it.
    /// </summary>
    /// <param name="close">Close price of the bar.</param>
    internal void Add(double close)
        => _trend = double.IsNaN(_trend)
            ? Sma.Increment(_closes, _trendPeriods, close) // NaN until the window is full
            : Ema.Increment(_k, _trend, close);

    /// <summary>
    /// Copies the trend, which is the whole state once it is seeded.
    /// </summary>
    /// <returns>Trend through the last bar added, or NaN while its seed is incomplete.</returns>
    internal double Capture() => _trend;

    /// <summary>
    /// Restores a seeded trend taken by <see cref="Capture"/>.
    /// </summary>
    /// <param name="trend">Trend to restore, not NaN.</param>
    internal void Restore(double trend) => _trend = trend;

    /// <summary>
    /// Sets this state to a copy of <paramref name="other"/>, which has the same settings.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(HammerState other)
    {
        _closes.CopyFrom(other._closes);
        _trend = other._trend;
    }

    /// <summary>
    /// Writes this state for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    internal void Write(BinaryWriter writer)
    {
        writer.Write(_trend);
        SnapshotCodec.WriteWindow(writer, _closes);
    }

    /// <summary>
    /// Reads a state written by <see cref="Write"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Sets this state to the one read.</returns>
    /// <exception cref="InvalidDataException">The window holds more values than this state keeps.</exception>
    internal Action Read(BinaryReader reader)
    {
        double trend = reader.ReadDouble();
        double[] closes = SnapshotCodec.ReadWindow(reader, _trendPeriods);

        return () => {
            _trend = trend;
            SnapshotCodec.LoadWindow(_closes, closes);
        };
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _closes.Clear();
        _trend = double.NaN;
    }

    private Match ToMatch(CandleProperties candle, CandleResult? prior)
    {
        // a confirmation takes precedence over a new signal
        if (prior?.Match == Match.BullSignal && candle.Close > prior.Candle.Close)
        {
            return Match.BullConfirmed;
        }

        if (prior?.Match == Match.BearSignal && candle.Close < prior.Candle.Close)
        {
            return Match.BearConfirmed;
        }

        (decimal? wick, decimal? oppositeWick) = _inverted
            ? (candle.UpperWick, candle.LowerWick)
            : (candle.LowerWick, candle.UpperWick);

        // multiplied, not divided, so a bar with no body can match
        if (candle.Size <= 0
            || wick < _minWickRatio * candle.Body
            || oppositeWick > _maxOppositeWickFraction * candle.Size
            || double.IsNaN(_trend))
        {
            return Match.None;
        }

        // both rounded to 15 digits, since an average in double is inexact in its last ones
        decimal bodyLow = DeMath.ToDecimal((double)Math.Min(candle.Open, candle.Close));
        decimal trend = DeMath.ToDecimal(_trend);

        return bodyLow < trend ? Match.BullSignal
            : bodyLow > trend ? Match.BearSignal
            : Match.None;
    }
}
