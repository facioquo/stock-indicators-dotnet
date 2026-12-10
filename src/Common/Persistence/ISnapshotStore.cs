using System.Diagnostics.CodeAnalysis;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Saves and loads chain snapshots by key, in storage you choose: a database, blob storage, or files.
/// </summary>
/// <remarks>
/// The bytes belong to the library: store them as they are. Replace a record whole and, where the
/// storage allows, atomically, so a failure part way through a save leaves the previous snapshot
/// readable. One process writes a stream's records at a time.
/// </remarks>
[Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
public interface ISnapshotStore
{
    /// <summary>
    /// Loads the snapshot saved under a key.
    /// </summary>
    /// <param name="key">Key of the snapshot.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The saved bytes, or <c>null</c> when nothing is saved under the key.</returns>
    ValueTask<byte[]?> LoadAsync(SnapshotKey key, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a snapshot under a key, replacing what was saved there.
    /// </summary>
    /// <param name="key">Key of the snapshot.</param>
    /// <param name="snapshot">Bytes to save.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes when the snapshot is saved.</returns>
    ValueTask SaveAsync(SnapshotKey key, ReadOnlyMemory<byte> snapshot, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the snapshot saved under a key, if any.
    /// </summary>
    /// <param name="key">Key of the snapshot.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>A task that completes when nothing is saved under the key.</returns>
    ValueTask DeleteAsync(SnapshotKey key, CancellationToken cancellationToken);
}
