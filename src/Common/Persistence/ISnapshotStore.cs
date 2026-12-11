using System.Diagnostics.CodeAnalysis;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Saves and loads chain snapshots by stream, in storage you choose: a database, blob storage, or files.
/// </summary>
/// <remarks>
/// A stream has one record: the snapshot of the chain that last saved it. The bytes belong to the
/// library: store them as they are. Replace a record whole and, where the storage allows, atomically,
/// so a failure part way through a save leaves the previous snapshot readable. One process writes a
/// stream's record at a time.
/// </remarks>
[Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
public interface ISnapshotStore
{
    /// <summary>
    /// Loads the snapshot saved for a stream.
    /// </summary>
    /// <param name="stream">Your name for the stream, such as a symbol and interval.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The saved bytes, or <c>null</c> when nothing is saved for the stream.</returns>
    ValueTask<byte[]?> LoadAsync(string stream, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a stream's snapshot, replacing what was saved for it.
    /// </summary>
    /// <param name="stream">Your name for the stream.</param>
    /// <param name="snapshot">Bytes to save.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes when the snapshot is saved.</returns>
    ValueTask SaveAsync(string stream, ReadOnlyMemory<byte> snapshot, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a stream's snapshot, if any.
    /// </summary>
    /// <param name="stream">Your name for the stream.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>A task that completes when nothing is saved for the stream.</returns>
    ValueTask DeleteAsync(string stream, CancellationToken cancellationToken);
}
