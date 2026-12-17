using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// The diagnostic and documentation of the experimental buffer list snapshot members.
/// </summary>
internal static class ListSnapshotApi
{
    /// <summary>
    /// Diagnostic reported where the experimental list snapshot members are used.
    /// </summary>
    internal const string DiagnosticId = "FQSI0002";

    /// <summary>
    /// Page that explains the diagnostic.
    /// </summary>
    internal const string DiagnosticUrl = "https://dotnet.stockindicators.dev/guide/styles/buffer#persist-and-restore";

    /// <summary>
    /// Encoding of the snapshot text, which rejects invalid UTF-8 instead of replacing it.
    /// Held here, not in the generic list, so every list type shares one instance.
    /// </summary>
    internal static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
}

// A snapshot is laid out as: magic, format version, then the identity, state shape and result shape
// as length-prefixed UTF-8, the configuration block, the pruned count, the result count, the result
// columns block, the state block, and a SHA-256 checksum of every byte before it. Integers are little-endian.
// A change to this layout bumps ListSnapshotFormatVersion; a restore rejects every other version and
// never converts an older snapshot.
public abstract partial class BufferList<TResult>
{
    private const byte ListSnapshotFormatVersion = 1;

    private const int ChecksumLength = SHA256.HashSizeInBytes;

    private static ReadOnlySpan<byte> ListMagic => "FQLS"u8;

    /// <summary>
    /// Gets the list's kind and every constructor parameter, which a snapshot is bound to,
    /// or <c>null</c> when the list does not support snapshots.
    /// </summary>
    private protected virtual string? SnapshotIdentity => null;

    /// <summary>
    /// Gets the list type the generated snapshot code belongs to, so a subclass that may add
    /// state of its own does not claim snapshot support.
    /// </summary>
    private protected virtual Type? SnapshotType => null;

    /// <summary>
    /// Gets the names and types of the state fields, in the order the state is written.
    /// </summary>
    private protected virtual string SnapshotStateShape => string.Empty;

    /// <summary>
    /// Gets the names and types of the result members, in column order.
    /// </summary>
    private protected virtual string SnapshotResultShape => string.Empty;

    /// <summary>
    /// Gets the length of the result columns for a result count.
    /// </summary>
    /// <param name="count">Number of results.</param>
    /// <returns>The length in bytes.</returns>
    /// <exception cref="NotSupportedException">The list does not support snapshots.</exception>
    private protected virtual long SnapshotResultsLength(int count) => throw new NotSupportedException();

    /// <summary>
    /// Writes the result columns.
    /// </summary>
    /// <param name="output">Block of <see cref="SnapshotResultsLength"/> zeroed bytes.</param>
    /// <param name="results">Results, oldest first.</param>
    /// <exception cref="NotSupportedException">The list does not support snapshots.</exception>
    private protected virtual void WriteSnapshotResults(Span<byte> output, ReadOnlySpan<TResult> results)
        => throw new NotSupportedException();

    /// <summary>
    /// Reads the result columns, changing nothing.
    /// </summary>
    /// <param name="input">Block of <see cref="SnapshotResultsLength"/> bytes.</param>
    /// <param name="count">Number of results.</param>
    /// <returns>The results, oldest first.</returns>
    /// <exception cref="InvalidDataException">A value is out of range.</exception>
    /// <exception cref="NotSupportedException">The list does not support snapshots.</exception>
    private protected virtual TResult[] ReadSnapshotResults(ReadOnlySpan<byte> input, int count)
        => throw new NotSupportedException();

    /// <summary>
    /// Writes every read-only value, which a restore compares with the list's own.
    /// </summary>
    /// <param name="writer">Configuration writer.</param>
    private protected virtual void WriteSnapshotConfig(BinaryWriter writer)
    {
        // no configuration by default
    }

    /// <summary>
    /// Writes every state field that can change after construction.
    /// </summary>
    /// <param name="writer">State writer.</param>
    private protected virtual void WriteSnapshotState(BinaryWriter writer)
    {
        // no state beyond the results by default
    }

    /// <summary>
    /// Reads state written by <see cref="WriteSnapshotState"/>, changing nothing.
    /// </summary>
    /// <param name="reader">State reader.</param>
    /// <returns>Applies the state.</returns>
    /// <exception cref="InvalidDataException">A value is out of range.</exception>
    private protected virtual Action ReadSnapshotState(BinaryReader reader) => static () => { };

    /// <summary>
    /// Gets a value indicating whether <see cref="CaptureSnapshot"/> and <see cref="RestoreSnapshot"/>
    /// work on this list.
    /// </summary>
    /// <remarks>
    /// A subclass of a supported list is not supported: it may keep state of its own, which a restore
    /// would silently drop.
    /// </remarks>
    [Experimental(ListSnapshotApi.DiagnosticId, UrlFormat = ListSnapshotApi.DiagnosticUrl)]
    public bool SupportsSnapshots => IsSnapshotCapable;

    private bool IsSnapshotCapable => SnapshotIdentity is not null && SnapshotType == GetType();

    /// <summary>
    /// Captures the list's results and state, so a later process can resume adding with
    /// <see cref="RestoreSnapshot"/> instead of adding the source history again.
    /// </summary>
    /// <remarks>
    /// The snapshot is bound to the list's type and every constructor parameter. <see cref="MaxListSize"/>
    /// and <see cref="ThrowOnOutOfOrder"/> are not part of it. Store the bytes as they are; their format
    /// belongs to the library.
    /// </remarks>
    /// <returns>The snapshot, which does not change as the list keeps adding.</returns>
    /// <exception cref="NotSupportedException">The list does not support snapshots; see <see cref="SupportsSnapshots"/>.</exception>
    /// <exception cref="OverflowException">The snapshot would be larger than an array can hold; keep fewer results with <see cref="MaxListSize"/>.</exception>
    [Experimental(ListSnapshotApi.DiagnosticId, UrlFormat = ListSnapshotApi.DiagnosticUrl)]
    public byte[] CaptureSnapshot()
    {
        string identity = RequireSnapshotIdentity();
        TResult[] results = _internalList.ToArray();
        byte[] config = Encode(WriteSnapshotConfig);
        byte[] state = Encode(WriteSnapshotState);

        byte[] identityBytes = ListSnapshotApi.StrictUtf8.GetBytes(identity);
        byte[] stateShape = ListSnapshotApi.StrictUtf8.GetBytes(SnapshotStateShape);
        byte[] resultShape = ListSnapshotApi.StrictUtf8.GetBytes(SnapshotResultShape);
        int resultsLength = checked((int)SnapshotResultsLength(results.Length));

        // sized up front, so the snapshot is written once into its final array
        int length = checked(ListMagic.Length + 1
            + BlockLength(identityBytes.Length) + BlockLength(stateShape.Length) + BlockLength(resultShape.Length)
            + BlockLength(config.Length)
            + (2 * sizeof(int))
            + BlockLength(resultsLength) + BlockLength(state.Length)
            + ChecksumLength);

        byte[] snapshot = new byte[length];
        Span<byte> output = snapshot;

        ListMagic.CopyTo(output);
        output[ListMagic.Length] = ListSnapshotFormatVersion;
        output = output[(ListMagic.Length + 1)..];

        PutBlock(ref output, identityBytes);
        PutBlock(ref output, stateShape);
        PutBlock(ref output, resultShape);
        PutBlock(ref output, config);
        PutInt32(ref output, PrunedCount);
        PutInt32(ref output, results.Length);
        PutInt32(ref output, resultsLength);
        WriteSnapshotResults(output[..resultsLength], results);
        output = output[resultsLength..];
        PutBlock(ref output, state);

        SHA256.HashData(snapshot.AsSpan(..^ChecksumLength), snapshot.AsSpan(^ChecksumLength..));
        return snapshot;
    }

    /// <summary>
    /// Replaces this list's results and state with a snapshot's, so it continues as the captured list would.
    /// </summary>
    /// <remarks>
    /// Build the list with the same constructor parameters first. The snapshot is checked in full
    /// before anything changes, so a rejected snapshot leaves the list as it was.
    /// </remarks>
    /// <param name="snapshot">Bytes from <see cref="CaptureSnapshot"/>.</param>
    /// <exception cref="NotSupportedException">The list does not support snapshots; see <see cref="SupportsSnapshots"/>.</exception>
    /// <exception cref="InvalidDataException">
    /// The input is not a list snapshot, has another format version, does not match its checksum,
    /// was captured from another list type or configuration or library layout, holds more results than
    /// <see cref="MaxListSize"/>, holds a count its blocks cannot hold, or holds a window over its capacity or a flag
    /// that is neither 0 nor 1. The checksum catches damage, not a deliberate change: restore only bytes you stored.
    /// </exception>
    [Experimental(ListSnapshotApi.DiagnosticId, UrlFormat = ListSnapshotApi.DiagnosticUrl)]
    public void RestoreSnapshot(ReadOnlySpan<byte> snapshot)
    {
        string identity = RequireSnapshotIdentity();
        ReadOnlySpan<byte> input = OpenListSnapshot(snapshot);

        string snapshotIdentity = TakeString(ref input);
        if (snapshotIdentity != identity)
        {
            throw new InvalidDataException($"Snapshot is for {snapshotIdentity}, not {identity}.");
        }

        if (TakeString(ref input) != SnapshotStateShape || TakeString(ref input) != SnapshotResultShape)
        {
            throw new InvalidDataException($"Snapshot of {identity} was written with another state or result layout.");
        }

        // the identity is written by hand; the configuration catches a value it leaves out
        if (!TakeBlock(ref input).SequenceEqual(Encode(WriteSnapshotConfig)))
        {
            throw new InvalidDataException($"Snapshot of {identity} was captured from a list configured differently.");
        }

        int prunedCount = TakeInt32(ref input);
        int count = TakeInt32(ref input);

        if (prunedCount < 0 || count < 0 || prunedCount > int.MaxValue - count)
        {
            throw new InvalidDataException("Snapshot result or pruned count is out of range.");
        }

        if (count > MaxListSize)
        {
            throw new InvalidDataException($"Snapshot holds {count} results, more than the MaxListSize of {MaxListSize}.");
        }

        ReadOnlySpan<byte> resultBlock = TakeBlock(ref input);
        if (resultBlock.Length != SnapshotResultsLength(count))
        {
            throw new InvalidDataException("Snapshot result columns do not match the result count.");
        }

        // a list keeps whatever order it was given, so a restore takes the results as captured
        TResult[] results = ReadSnapshotResults(resultBlock, count);

        ReadOnlySpan<byte> stateBlock = TakeBlock(ref input);
        if (!input.IsEmpty)
        {
            throw new InvalidDataException("Snapshot is longer than its layout.");
        }

        Action applyState;
        using (MemoryStream stream = new(stateBlock.ToArray(), writable: false))
        using (BinaryReader reader = new(stream, ListSnapshotApi.StrictUtf8))
        {
            try
            {
                applyState = ReadSnapshotState(reader);
            }
            catch (EndOfStreamException ex)
            {
                throw new InvalidDataException("Snapshot state is shorter than its layout.", ex);
            }

            if (stream.Position != stream.Length)
            {
                throw new InvalidDataException("Snapshot state is longer than its layout.");
            }
        }

        // everything is checked; nothing above changed the list
        _internalList.Clear();
        foreach (TResult result in results)
        {
            _internalList.Add(result);
        }

        PrunedCount = prunedCount;
        applyState();
    }

    private string RequireSnapshotIdentity()
        => IsSnapshotCapable
            ? SnapshotIdentity!
            : throw new NotSupportedException($"{(string.IsNullOrEmpty(Name) ? GetType().Name : Name)} does not support snapshots.");

    private static byte[] Encode(Action<BinaryWriter> write)
    {
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, ListSnapshotApi.StrictUtf8, leaveOpen: true))
        {
            write(writer);
        }

        return stream.ToArray();
    }

    private static ReadOnlySpan<byte> OpenListSnapshot(ReadOnlySpan<byte> snapshot)
    {
        if (snapshot.Length < ListMagic.Length + 1 || !snapshot[..ListMagic.Length].SequenceEqual(ListMagic))
        {
            throw new InvalidDataException("Input is not a buffer list snapshot.");
        }

        // the version comes before the checksum: where the checksum sits belongs to the version's layout
        byte version = snapshot[ListMagic.Length];
        if (version != ListSnapshotFormatVersion)
        {
            throw new InvalidDataException(
                $"Snapshot format {version} is not supported; expected {ListSnapshotFormatVersion}.");
        }

        if (snapshot.Length < ListMagic.Length + 1 + ChecksumLength)
        {
            throw new InvalidDataException("Snapshot is shorter than its layout.");
        }

        ReadOnlySpan<byte> body = snapshot[..^ChecksumLength];
        Span<byte> checksum = stackalloc byte[ChecksumLength];
        SHA256.HashData(body, checksum);

        return checksum.SequenceEqual(snapshot[^ChecksumLength..])
            ? body[(ListMagic.Length + 1)..]
            : throw new InvalidDataException("Snapshot does not match its checksum; it changed after it was captured.");
    }

    private static int BlockLength(int length) => sizeof(int) + length;

    private static void PutInt32(ref Span<byte> output, int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(output, value);
        output = output[sizeof(int)..];
    }

    private static void PutBlock(ref Span<byte> output, ReadOnlySpan<byte> block)
    {
        PutInt32(ref output, block.Length);
        block.CopyTo(output);
        output = output[block.Length..];
    }

    private static int TakeInt32(ref ReadOnlySpan<byte> input)
    {
        if (input.Length < sizeof(int))
        {
            throw new InvalidDataException("Snapshot is shorter than its layout.");
        }

        int value = BinaryPrimitives.ReadInt32LittleEndian(input);
        input = input[sizeof(int)..];
        return value;
    }

    private static ReadOnlySpan<byte> TakeBlock(ref ReadOnlySpan<byte> input)
    {
        int length = TakeInt32(ref input);

        if (length < 0 || length > input.Length)
        {
            throw new InvalidDataException("Snapshot block length is out of range.");
        }

        ReadOnlySpan<byte> block = input[..length];
        input = input[length..];
        return block;
    }

    private static string TakeString(ref ReadOnlySpan<byte> input)
    {
        ReadOnlySpan<byte> bytes = TakeBlock(ref input);

        try
        {
            return ListSnapshotApi.StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("Snapshot text is not valid UTF-8.", ex);
        }
    }
}
