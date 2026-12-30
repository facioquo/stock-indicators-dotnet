using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Keeps chain snapshots as files in one directory.
/// </summary>
/// <remarks>
/// Each stream's record is one file, named for the stream: its letters, digits, <c>-</c>, and <c>_</c>,
/// with any other character as <c>_</c>, then a short hash of the whole name, such as
/// <c>MSFT_1m-3f2a9c41d0b7.fqhs</c> for <c>MSFT:1m</c>. Any name is a safe file name on every platform,
/// and names that differ only in case or punctuation stay apart. A save writes a temporary file
/// beside the record, then moves it over the record, so a failure part way through leaves the
/// previous snapshot readable.
/// </remarks>
/// <param name="directory">Directory for the snapshot files, created on the first save.</param>
[Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
public sealed class FileSnapshotStore(string directory) : ISnapshotStore
{
    private const string Extension = ".fqhs";

    /// <summary>
    /// Gets the directory the snapshot files are in.
    /// </summary>
    public string Directory { get; } = Path.GetFullPath(
        string.IsNullOrWhiteSpace(directory)
            ? throw new ArgumentException("Directory must name a path.", nameof(directory))
            : directory);

    /// <inheritdoc/>
    public async ValueTask<byte[]?> LoadAsync(string stream, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(PathOf(stream), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public async ValueTask SaveAsync(string stream, ReadOnlyMemory<byte> snapshot, CancellationToken cancellationToken)
    {
        string path = PathOf(stream);
        string temporary = string.Create(CultureInfo.InvariantCulture, $"{path}.{Guid.NewGuid():N}.tmp");

        System.IO.Directory.CreateDirectory(Directory);

        try
        {
            FileStream file = new(
                temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough);

            await using (file.ConfigureAwait(false))
            {
                await file.WriteAsync(snapshot, cancellationToken).ConfigureAwait(false);

                // written through to disk before the move, so a crash never leaves the record pointing at unwritten bytes
                await file.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>
    /// Deletes a stream's snapshot, if any, such as for a stream you no longer run.
    /// </summary>
    /// <param name="stream">Your name for the stream.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>A task that completes when nothing is saved for the stream.</returns>
    public ValueTask DeleteAsync(string stream, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = PathOf(stream);

        // the directory is created on the first save, so a store that never saved has nothing to delete
        if (System.IO.Directory.Exists(Directory))
        {
            File.Delete(path);
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Gets the file a stream's record is in.
    /// </summary>
    /// <param name="stream">Name of the stream.</param>
    /// <returns>Full path of the file.</returns>
    /// <exception cref="ArgumentException">The stream has no name.</exception>
    private string PathOf(string stream)
    {
        ArgumentException.ThrowIfNullOrEmpty(stream);

        const int maxReadable = 64;
        StringBuilder name = new(maxReadable + 20);

        foreach (char c in stream.Length > maxReadable ? stream[..maxReadable] : stream)
        {
            name.Append(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_');
        }

        // the readable part alone could collide ("a:b" and "a/b"), the hash of the whole name cannot
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(stream)))[..12];
        name.Append('-').Append(hash).Append(Extension);

        return Path.Combine(Directory, name.ToString());
    }
}
