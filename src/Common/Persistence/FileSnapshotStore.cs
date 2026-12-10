using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Keeps chain snapshots as files in one directory.
/// </summary>
/// <remarks>
/// Each record is one file named from its key: the SHA-256 of <see cref="SnapshotKey.Stream"/>, then
/// <see cref="SnapshotKey.Chain"/>, so any stream name is a safe file name on every platform and two
/// names that differ only in case stay apart. A save writes a temporary file beside the record, then
/// moves it over the record, so a failure part way through leaves the previous snapshot readable.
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
    public async ValueTask<byte[]?> LoadAsync(SnapshotKey key, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(PathOf(key), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public async ValueTask SaveAsync(SnapshotKey key, ReadOnlyMemory<byte> snapshot, CancellationToken cancellationToken)
    {
        string path = PathOf(key);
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

    /// <inheritdoc/>
    public ValueTask DeleteAsync(SnapshotKey key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        File.Delete(PathOf(key));
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Gets the file a key's record is in.
    /// </summary>
    /// <param name="key">Key of the record.</param>
    /// <returns>Full path of the file.</returns>
    /// <exception cref="ArgumentException">The key has no stream, or its chain is not a fingerprint.</exception>
    private string PathOf(SnapshotKey key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key.Stream, nameof(key));

        if (key.Chain is not { Length: 64 } chain || !chain.All(char.IsAsciiHexDigitLower))
        {
            throw new ArgumentException("The chain fingerprint must be 64 lowercase hexadecimal digits.", nameof(key));
        }

        string stream = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key.Stream)));
        return Path.Combine(Directory, string.Create(CultureInfo.InvariantCulture, $"{stream}.{chain}{Extension}"));
    }
}
