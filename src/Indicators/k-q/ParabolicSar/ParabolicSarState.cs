namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Parabolic SAR state shared by the series, the buffer list, and the stream hub.
/// </summary>
internal sealed class ParabolicSarState
{
    private readonly double _accelerationStep;
    private readonly double _maxAccelerationFactor;
    private readonly double _initialFactor;

    private double _accelerationFactor;
    private double _extremePoint;
    private double _priorSar;
    private bool _isRising;
    private bool _isInitialized;
    private bool _firstReversalFound;

    // the last two bars bound the next SAR
    private (double High, double Low) _olderBar;
    private (double High, double Low) _priorBar;
    private int _priorBarCount;

    internal ParabolicSarState(
        double accelerationStep,
        double maxAccelerationFactor,
        double initialFactor)
    {
        _accelerationStep = accelerationStep;
        _maxAccelerationFactor = maxAccelerationFactor;
        _initialFactor = initialFactor;
        Reset();
    }

    // mutable scalar state, as the stream hub records it for rollback and state snapshots
    internal readonly record struct Snapshot(
        double AccelerationFactor,
        double ExtremePoint,
        double PriorSar,
        bool IsRising,
        bool IsInitialized,
        bool FirstReversalFound);

    /// <summary>
    /// Gets the last two bars, oldest first, that bound the next SAR.
    /// </summary>
    internal IReadOnlyList<(double High, double Low)> PriorBars
        => _priorBarCount switch {
            0 => [],
            1 => [_priorBar],
            _ => [_olderBar, _priorBar]
        };

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    /// <returns>
    /// SAR and reversal flag, or NaN and null through the first reversal,
    /// since the trend before it is a guess.
    /// </returns>
    internal (double Sar, bool? IsReversal) Increment(double high, double low)
    {
        if (!_isInitialized)
        {
            _accelerationFactor = _initialFactor;
            _extremePoint = high;
            _priorSar = low;
            _isRising = true;  // initial guess
            _isInitialized = true;

            AddPriorBar(high, low);
            return (double.NaN, null);
        }

        bool isReversal;
        double psar;

        if (_isRising)
        {
            double sar = _priorSar + (_accelerationFactor * (_extremePoint - _priorSar));

            // SAR cannot be higher than last two lows
            if (_priorBarCount == 2)
            {
                sar = Math.Min(sar, Math.Min(_priorBar.Low, _olderBar.Low));
            }

            if (low < sar)
            {
                isReversal = true;
                psar = _extremePoint;

                _isRising = false;
                _accelerationFactor = _initialFactor;
                _extremePoint = low;
            }
            else
            {
                isReversal = false;
                psar = sar;

                if (high > _extremePoint)
                {
                    _extremePoint = high;
                    _accelerationFactor = Math.Min(
                        _accelerationFactor + _accelerationStep,
                        _maxAccelerationFactor);
                }
            }
        }
        else
        {
            double sar = _priorSar - (_accelerationFactor * (_priorSar - _extremePoint));

            // SAR cannot be lower than last two highs
            if (_priorBarCount == 2)
            {
                sar = Math.Max(sar, Math.Max(_priorBar.High, _olderBar.High));
            }

            if (high > sar)
            {
                isReversal = true;
                psar = _extremePoint;

                _isRising = true;
                _accelerationFactor = _initialFactor;
                _extremePoint = high;
            }
            else
            {
                isReversal = false;
                psar = sar;

                if (low < _extremePoint)
                {
                    _extremePoint = low;
                    _accelerationFactor = Math.Min(
                        _accelerationFactor + _accelerationStep,
                        _maxAccelerationFactor);
                }
            }
        }

        _priorSar = psar;
        AddPriorBar(high, low);

        if (!_firstReversalFound)
        {
            _firstReversalFound = isReversal;
            return (double.NaN, null);
        }

        return (psar, isReversal);
    }

    internal Snapshot Capture()
        => new(
            _accelerationFactor,
            _extremePoint,
            _priorSar,
            _isRising,
            _isInitialized,
            _firstReversalFound);

    /// <summary>
    /// Restores the scalar state; <see cref="PriorBars"/> is left as it is.
    /// </summary>
    /// <param name="s">Recorded state.</param>
    internal void Restore(in Snapshot s)
    {
        _accelerationFactor = s.AccelerationFactor;
        _extremePoint = s.ExtremePoint;
        _priorSar = s.PriorSar;
        _isRising = s.IsRising;
        _isInitialized = s.IsInitialized;
        _firstReversalFound = s.FirstReversalFound;
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        Restore(default);
        _olderBar = default;
        _priorBar = default;
        _priorBarCount = 0;
    }

    /// <summary>
    /// Adds a bar to <see cref="PriorBars"/>, dropping the oldest of two.
    /// </summary>
    /// <param name="high">High price.</param>
    /// <param name="low">Low price.</param>
    internal void AddPriorBar(double high, double low)
    {
        _olderBar = _priorBar;
        _priorBar = (high, low);
        _priorBarCount = Math.Min(_priorBarCount + 1, 2);
    }

    /// <summary>
    /// Copies the scalar state and the prior bars of another instance.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(ParabolicSarState other)
    {
        Restore(other.Capture());
        _olderBar = other._olderBar;
        _priorBar = other._priorBar;
        _priorBarCount = other._priorBarCount;
    }
}
