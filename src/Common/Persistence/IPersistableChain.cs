namespace FacioQuo.Stock.Indicators;

/// <summary>
/// What <see cref="ChainPersistence"/> needs from what it saves: capture, restore, and a change counter.
/// </summary>
internal interface IPersistableChain
{
    /// <summary>
    /// Gets the display name, for errors.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the counter that changes whenever anything a snapshot holds changes.
    /// </summary>
    long ChainRevision { get; }

    /// <summary>
    /// Gets the timestamp of the newest cached item, or <c>null</c> when nothing is cached.
    /// </summary>
    DateTime? NewestTimestamp { get; }

    /// <summary>
    /// Fingerprints the chain as it is built now.
    /// </summary>
    /// <returns>The fingerprint a <see cref="SnapshotKey"/> carries.</returns>
    /// <exception cref="NotSupportedException">The chain cannot be captured.</exception>
    string SnapshotFingerprint();

    /// <summary>
    /// Captures the chain with the fingerprint of the hubs captured.
    /// </summary>
    /// <param name="fingerprint">Fingerprint of the hubs the snapshot holds.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="NotSupportedException">The chain cannot be captured.</exception>
    byte[] CaptureChain(out string fingerprint);

    /// <summary>
    /// Replaces the chain's state with a snapshot's.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <exception cref="InvalidDataException">The snapshot does not fit the chain.</exception>
    void RestoreSnapshot(ReadOnlySpan<byte> snapshot);

    /// <summary>
    /// Releases the chain for another <see cref="ChainPersistence"/>.
    /// </summary>
    void ReleasePersistence();
}
