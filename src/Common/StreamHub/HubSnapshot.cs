using System.Buffers.Binary;
using System.Text;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// The persisted snapshot format, which the library alone writes and reads.
/// </summary>
/// <remarks>
/// <para>
/// Layout, little-endian: the ASCII magic <c>FQHS</c>, the format version byte, the hub lineage,
/// the result shape, the pruned boundary, the results as UTF-8 JSON, then the hub's own state.
/// A string or byte block is an <see cref="int"/> length followed by its bytes; the pruned
/// boundary is a presence byte followed by a stored timestamp. Nothing may follow the state.
/// </para>
/// <para>
/// Any change to this layout bumps <see cref="CurrentFormatVersion"/>; a read rejects every other
/// version and never converts an older snapshot.
/// </para>
/// </remarks>
/// <param name="FormatVersion">Version of this layout.</param>
/// <param name="Lineage">The hub's identity, after the identities of the hubs it is chained after.</param>
/// <param name="ResultShape">Name and members of the result type the results were written from.</param>
/// <param name="PrunedThrough">Newest timestamp the hub has pruned, which later input may not predate.</param>
/// <param name="Results">The result cache, as a UTF-8 JSON array.</param>
/// <param name="State">The hub's internal state, in the hub's own versioned encoding.</param>
internal sealed record HubSnapshot(
    byte FormatVersion,
    string Lineage,
    string ResultShape,
    DateTime? PrunedThrough,
    byte[] Results,
    byte[] State)
{
    /// <summary>
    /// Current layout version.
    /// </summary>
    internal const byte CurrentFormatVersion = 1;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static ReadOnlySpan<byte> Magic => "FQHS"u8;

    /// <summary>
    /// Encodes the snapshot.
    /// </summary>
    /// <returns>The encoded snapshot.</returns>
    internal byte[] Write()
    {
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream))
        {
            writer.Write(Magic);
            writer.Write(FormatVersion);
            WriteBlock(writer, StrictUtf8.GetBytes(Lineage));
            WriteBlock(writer, StrictUtf8.GetBytes(ResultShape));
            writer.Write(PrunedThrough is not null);

            if (PrunedThrough is DateTime prunedThrough)
            {
                writer.Write(SnapshotCodec.ToStored(prunedThrough));
            }

            WriteBlock(writer, Results);
            WriteBlock(writer, State);
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Decodes a snapshot written by <see cref="Write"/>.
    /// </summary>
    /// <param name="snapshot">Encoded snapshot.</param>
    /// <returns>The decoded snapshot.</returns>
    /// <exception cref="InvalidDataException">
    /// The input is not a snapshot, has another format version, or is shorter or longer than its layout.
    /// </exception>
    internal static HubSnapshot Read(ReadOnlySpan<byte> snapshot)
    {
        Reader reader = new(snapshot);

        if (snapshot.Length < Magic.Length + 1 || !reader.Take(Magic.Length).SequenceEqual(Magic))
        {
            throw new InvalidDataException("Input is not a stream hub snapshot.");
        }

        byte version = reader.Take(1)[0];

        if (version != CurrentFormatVersion)
        {
            throw new InvalidDataException(
                $"Snapshot format {version} is not supported; expected {CurrentFormatVersion}.");
        }

        string lineage = reader.TakeString();
        string resultShape = reader.TakeString();

        DateTime? prunedThrough = reader.Take(1)[0] switch {
            0 => null,
            1 => SnapshotCodec.FromStored(BinaryPrimitives.ReadInt64LittleEndian(reader.Take(sizeof(long)))),
            _ => throw new InvalidDataException("Snapshot pruned boundary flag is not 0 or 1.")
        };

        byte[] results = reader.TakeBlock().ToArray();
        byte[] state = reader.TakeBlock().ToArray();

        if (!reader.IsAtEnd)
        {
            throw new InvalidDataException("Snapshot is longer than its layout.");
        }

        return new HubSnapshot(version, lineage, resultShape, prunedThrough, results, state);
    }

    private static void WriteBlock(BinaryWriter writer, byte[] block)
    {
        writer.Write(block.Length);
        writer.Write(block);
    }

    /// <summary>
    /// Reads the layout's parts in order, refusing any read past the end.
    /// </summary>
    /// <param name="input">Encoded snapshot.</param>
    private ref struct Reader(ReadOnlySpan<byte> input)
    {
        private readonly ReadOnlySpan<byte> _input = input;
        private int _position;

        internal readonly bool IsAtEnd => _position == _input.Length;

        internal ReadOnlySpan<byte> Take(int count)
        {
            if (count < 0 || count > _input.Length - _position)
            {
                throw new InvalidDataException("Snapshot is shorter than its layout.");
            }

            ReadOnlySpan<byte> part = _input.Slice(_position, count);
            _position += count;
            return part;
        }

        internal ReadOnlySpan<byte> TakeBlock()
            => Take(BinaryPrimitives.ReadInt32LittleEndian(Take(sizeof(int))));

        internal string TakeString()
        {
            ReadOnlySpan<byte> bytes = TakeBlock();

            try
            {
                return StrictUtf8.GetString(bytes);
            }
            catch (DecoderFallbackException ex)
            {
                throw new InvalidDataException("Snapshot holds text that is not UTF-8.", ex);
            }
        }
    }
}
