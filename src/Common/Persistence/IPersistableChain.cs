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
    /// Captures the chain.
    /// </summary>
    /// <returns>The snapshot.</returns>
    /// <exception cref="NotSupportedException">The chain cannot be captured.</exception>
    byte[] CaptureSnapshot();

    /// <summary>
    /// Restores an empty chain from a snapshot. No item can arrive between the check, the restore, and what it returns.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <returns>
    /// The timestamp the source resumes from, which is the newest restored item, else the newest pruned
    /// one, or <c>null</c> when the snapshot accounts for neither;
    /// and the <see cref="ChainRevision"/> of the restored chain.
    /// </returns>
    /// <exception cref="InvalidDataException">The snapshot does not fit the chain.</exception>
    /// <exception cref="InvalidOperationException">The chain holds items.</exception>
    (DateTime? ResumeAfter, long Revision) RestoreSnapshot(ReadOnlySpan<byte> snapshot);

    /// <summary>
    /// Checks that the chain can be captured.
    /// </summary>
    /// <exception cref="NotSupportedException">The chain cannot be captured; the message names every hub in the way.</exception>
    void ThrowIfNotPersistable();

    /// <summary>
    /// Checks that the chain holds no items, which a restore would replace.
    /// </summary>
    /// <exception cref="InvalidOperationException">The chain holds items.</exception>
    void ThrowIfHoldsItems();

    /// <summary>
    /// Releases the chain for another <see cref="ChainPersistence"/>.
    /// </summary>
    void ReleasePersistence();
}
