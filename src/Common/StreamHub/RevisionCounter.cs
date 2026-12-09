namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Counts changes to a chain: one counter, shared by the root hub and every hub chained after it.
/// </summary>
/// <remarks>
/// Each hub advances it from its own lock, and a two-series hub can change from another chain's
/// lock, so every read and write is atomic.
/// </remarks>
internal sealed class RevisionCounter
{
    private long _value;

    /// <summary>
    /// Gets the number of changes so far.
    /// </summary>
    internal long Value => Interlocked.Read(ref _value);

    /// <summary>
    /// Records one change.
    /// </summary>
    internal void Advance() => Interlocked.Increment(ref _value);
}
