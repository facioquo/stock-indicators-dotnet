namespace FacioQuo.Stock.Indicators;

/// <summary>
/// What <see cref="ChainPersistence"/> needs from what it saves: capture, restore, and a change counter.
/// </summary>
internal interface IPersistableChain
{
    /// <summary>
    /// Gets the counter that changes whenever anything a snapshot holds changes.
    /// </summary>
    long ChainRevision { get; }

    /// <summary>
    /// Gets the timestamp of the newest cached item, or <c>null</c> when nothing is cached.
    /// </summary>
    DateTime? NewestTimestamp { get; }

    /// <summary>
    /// Captures the chain.
    /// </summary>
    /// <returns>The snapshot.</returns>
    /// <exception cref="NotSupportedException">The chain cannot be captured.</exception>
    byte[] CaptureSnapshot();

    /// <summary>
    /// Replaces the chain's state with a snapshot's.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <exception cref="InvalidDataException">The snapshot does not fit the chain.</exception>
    void RestoreSnapshot(ReadOnlySpan<byte> snapshot);

    /// <summary>
    /// Checks that the chain can be captured.
    /// </summary>
    /// <exception cref="NotSupportedException">The chain cannot be captured; the message names every hub in the way.</exception>
    void ThrowIfNotPersistable();

    /// <summary>
    /// Releases the chain for another <see cref="ChainPersistence"/>.
    /// </summary>
    void ReleasePersistence();
}
