namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental pivot point state shared by the series, buffer list, and stream hub.
/// Each window's levels come from the prior window's open, high, low, and close.
/// </summary>
internal sealed class PivotPointsState
{
    private readonly BarInterval _windowSize;
    private readonly PivotPointType _pointType;

    private bool _isStarted;
    private int _windowId;
    private double _windowHigh;
    private double _windowLow;
    private double _windowOpen;
    private double _windowClose;
    private WindowPoint? _windowPoint;

    internal PivotPointsState(BarInterval windowSize, PivotPointType pointType)
    {
        _windowSize = windowSize;
        _pointType = pointType;
        Reset();
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="bar">Next bar, time sorted.</param>
    /// <returns>Levels from the prior window, or null during the first window.</returns>
    internal WindowPoint? Increment(IBar bar)
    {
        int windowEval = PivotPoints.GetWindowNumber(bar.Timestamp, _windowSize);

        if (!_isStarted)
        {
            _isStarted = true;
            _windowId = windowEval;
            _windowHigh = (double)bar.High;
            _windowLow = (double)bar.Low;
            _windowOpen = (double)bar.Open;
        }
        else if (windowEval != _windowId)
        {
            _windowId = windowEval;

            if (_pointType == PivotPointType.Woodie)
            {
                _windowOpen = (double)bar.Open;
            }

            _windowPoint = PivotPoints.GetPivotPoint(
                _pointType, _windowOpen, _windowHigh, _windowLow, _windowClose);

            _windowOpen = (double)bar.Open;
            _windowHigh = (double)bar.High;
            _windowLow = (double)bar.Low;
        }

        _windowHigh = (double)bar.High > _windowHigh ? (double)bar.High : _windowHigh;
        _windowLow = (double)bar.Low < _windowLow ? (double)bar.Low : _windowLow;
        _windowClose = (double)bar.Close;

        return _windowPoint;
    }

    /// <summary>
    /// Sets this state to a copy of <paramref name="other"/>, which has the same settings.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(PivotPointsState other)
    {
        _isStarted = other._isStarted;
        _windowId = other._windowId;
        _windowHigh = other._windowHigh;
        _windowLow = other._windowLow;
        _windowOpen = other._windowOpen;
        _windowClose = other._windowClose;
        _windowPoint = other._windowPoint;
    }

    /// <summary>
    /// Writes this state for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    internal void Write(BinaryWriter writer)
    {
        writer.Write(_isStarted);
        writer.Write(_windowId);
        writer.Write(_windowHigh);
        writer.Write(_windowLow);
        writer.Write(_windowOpen);
        writer.Write(_windowClose);
        writer.Write(_windowPoint is not null);

        foreach (double? level in Levels(_windowPoint ?? new WindowPoint()))
        {
            writer.Write(level ?? double.NaN);
        }
    }

    /// <summary>
    /// Reads a state written by <see cref="Write"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Sets this state to the one read.</returns>
    internal Action Read(BinaryReader reader)
    {
        bool isStarted = SnapshotCodec.ReadFlag(reader);
        int windowId = reader.ReadInt32();
        double windowHigh = reader.ReadDouble();
        double windowLow = reader.ReadDouble();
        double windowOpen = reader.ReadDouble();
        double windowClose = reader.ReadDouble();
        bool hasWindowPoint = SnapshotCodec.ReadFlag(reader);
        double?[] levels = new double?[9];

        for (int i = 0; i < levels.Length; i++)
        {
            levels[i] = reader.ReadDouble().NaN2Null();
        }

        WindowPoint? windowPoint = hasWindowPoint
            ? new() {
                PP = levels[0],
                S1 = levels[1], S2 = levels[2], S3 = levels[3], S4 = levels[4],
                R1 = levels[5], R2 = levels[6], R3 = levels[7], R4 = levels[8]
            }
            : null;

        return () => {
            _isStarted = isStarted;
            _windowId = windowId;
            _windowHigh = windowHigh;
            _windowLow = windowLow;
            _windowOpen = windowOpen;
            _windowClose = windowClose;
            _windowPoint = windowPoint;
        };
    }

    private static double?[] Levels(WindowPoint point)
        => [point.PP, point.S1, point.S2, point.S3, point.S4, point.R1, point.R2, point.R3, point.R4];

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _isStarted = false;
        _windowPoint = null;
    }
}
