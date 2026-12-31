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
    /// Restores an empty chain from a snapshot, matching the hubs it can. No item can arrive between the check, the restore, and what it returns.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <returns>What the restore brought back.</returns>
    /// <exception cref="InvalidDataException">The snapshot cannot be read, or does not fit the root or a hub it matches.</exception>
    /// <exception cref="InvalidOperationException">The chain holds items.</exception>
    RestoredChain RestoreSnapshot(ReadOnlySpan<byte> snapshot);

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

/// <summary>
/// What a restore for <see cref="ChainPersistence"/> brought back.
/// </summary>
/// <param name="ResumeAfter">
/// The timestamp the source resumes from, which is the newest restored item, else the newest pruned
/// one, or <c>null</c> when the snapshot accounts for neither.
/// </param>
/// <param name="Revision">The <see cref="IPersistableChain.ChainRevision"/> of the restored chain.</param>
/// <param name="AddedHubs">The chain's hubs with no record, calculated from the restored items.</param>
/// <param name="RemovedHubs">The records with no hub, which were dropped.</param>
internal sealed record RestoredChain(
    DateTime? ResumeAfter,
    long Revision,
    IReadOnlyList<string> AddedHubs,
    IReadOnlyList<string> RemovedHubs);
