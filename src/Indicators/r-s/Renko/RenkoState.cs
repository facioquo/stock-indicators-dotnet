namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Renko state shared by the series, buffer list, and stream hub.
/// The first bar sets the baseline brick; each later bar adds zero or more bricks.
/// </summary>
internal sealed class RenkoState
{
    private readonly decimal _brickSize;
    private readonly EndType _endType;

    private RenkoResult? _lastBrick;

    // high, low, and volume of the bars since the last brick
    private decimal _h;
    private decimal _l;
    private decimal _sumV;

    internal RenkoState(decimal brickSize, EndType endType)
    {
        _brickSize = brickSize;
        _endType = endType;
        Reset();
    }

    /// <summary>
    /// Advances the state by one bar.
    /// </summary>
    /// <param name="bar">Next bar, time sorted.</param>
    /// <param name="bricks">Receives the bricks the bar completes, in order.</param>
    internal void Increment(IBar bar, List<RenkoResult> bricks)
    {
        if (_lastBrick is null)
        {
            decimal baseline = Math.Round(bar.Close, Math.Max(_brickSize.GetDecimalPlaces() - 1, 0));

            _lastBrick = new(
                bar.Timestamp,
                Open: baseline, 0, 0,
                Close: baseline, 0, false);

            return;
        }

        _h = Math.Max(_h, bar.High);
        _l = Math.Min(_l, bar.Low);
        _sumV += bar.Volume;

        int newBrickQty = Renko.GetNewBrickQuantity(bar, _lastBrick, _brickSize, _endType);
        int absBrickQty = Math.Abs(newBrickQty);
        bool isUp = newBrickQty >= 0;

        if (absBrickQty == 0)
        {
            return;
        }

        decimal v = _sumV / absBrickQty;

        for (int b = 0; b < absBrickQty; b++)
        {
            decimal o = isUp
                ? Math.Max(_lastBrick.Open, _lastBrick.Close)
                : Math.Min(_lastBrick.Open, _lastBrick.Close);

            decimal c = isUp ? o + _brickSize : o - _brickSize;

            _lastBrick = new(bar.Timestamp, o, _h, _l, c, v, isUp);
            bricks.Add(_lastBrick);
        }

        ResetAccumulators();
    }

    /// <summary>
    /// Sets this state to a copy of <paramref name="other"/>, which has the same settings.
    /// </summary>
    /// <param name="other">State to copy.</param>
    internal void CopyFrom(RenkoState other)
    {
        _lastBrick = other._lastBrick;
        _h = other._h;
        _l = other._l;
        _sumV = other._sumV;
    }

    /// <summary>
    /// Restarts from a brick already built, as of the bar that completed it.
    /// </summary>
    /// <param name="lastBrick">Last brick built.</param>
    internal void Restore(RenkoResult lastBrick)
    {
        _lastBrick = lastBrick;
        ResetAccumulators();
    }

    /// <summary>
    /// Writes this state for a snapshot record.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    internal void Write(BinaryWriter writer)
    {
        writer.Write(_h);
        writer.Write(_l);
        writer.Write(_sumV);
        writer.Write(_lastBrick is not null);

        if (_lastBrick is RenkoResult brick)
        {
            writer.Write(SnapshotCodec.ToStored(brick.Timestamp));
            writer.Write(brick.Open);
            writer.Write(brick.High);
            writer.Write(brick.Low);
            writer.Write(brick.Close);
            writer.Write(brick.Volume);
            writer.Write(brick.IsUp);
        }
    }

    /// <summary>
    /// Reads a state written by <see cref="Write"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Sets this state to the one read.</returns>
    /// <exception cref="InvalidDataException">The brick's timestamp is out of range.</exception>
    internal Action Read(BinaryReader reader)
    {
        decimal h = reader.ReadDecimal();
        decimal l = reader.ReadDecimal();
        decimal sumV = reader.ReadDecimal();

        RenkoResult? lastBrick = SnapshotCodec.ReadFlag(reader)
            ? new(
                SnapshotCodec.FromStored(reader.ReadInt64()),
                reader.ReadDecimal(),
                reader.ReadDecimal(),
                reader.ReadDecimal(),
                reader.ReadDecimal(),
                reader.ReadDecimal(),
                SnapshotCodec.ReadFlag(reader))
            : null;

        return () => {
            _lastBrick = lastBrick;
            _h = h;
            _l = l;
            _sumV = sumV;
        };
    }

    /// <summary>
    /// Returns the state to before the first bar.
    /// </summary>
    internal void Reset()
    {
        _lastBrick = null;
        ResetAccumulators();
    }

    private void ResetAccumulators()
    {
        _h = decimal.MinValue;
        _l = decimal.MaxValue;
        _sumV = 0;
    }
}
