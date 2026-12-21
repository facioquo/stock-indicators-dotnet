namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Counts changes to a chain: one counter, shared by the root hub and every hub chained after it.
/// </summary>
/// <remarks>
/// <para>
/// It counts only once read, so a chain nobody saves pays one plain read per change instead of an
/// atomic increment. A change that missed the first read's flag finished under a hub lock that the
/// next capture takes afterward, so that capture includes it.
/// </para>
/// <para>
/// Each hub advances it from its own lock, and a two-series hub can change from another chain's
/// lock, so every read and write is atomic.
/// </para>
/// </remarks>
internal sealed class RevisionCounter
{
    private long _value;
    private bool _counting;

    /// <summary>
    /// Gets the number of changes since the first read, which starts at 1.
    /// </summary>
    internal long Value
    {
        get {
            if (!Volatile.Read(ref _counting))
            {
                Volatile.Write(ref _counting, true);

                // never 0, so a saver that starts from 0 still saves the first time
                Interlocked.CompareExchange(ref _value, 1, 0);
            }

            return Interlocked.Read(ref _value);
        }
    }

    /// <summary>
    /// Records one change, once the counter has been read.
    /// </summary>
    internal void Advance()
    {
        if (Volatile.Read(ref _counting))
        {
            Interlocked.Increment(ref _value);
        }
    }
}
