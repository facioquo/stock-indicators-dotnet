using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// The persisted chain snapshot format, which the library alone writes and reads.
/// </summary>
/// <remarks>
/// <para>
/// Layout, little-endian: the ASCII magic <c>FQHS</c>, the format version byte, the root hub's
/// identity, the shape of its items, its pruned boundary, its cached items in the root's own
/// encoding (the <see cref="SnapshotItems"/> binary layout for bars and trade ticks), the record
/// count, then each subscribed hub's lineage and record, and last a SHA-256 checksum of every
/// byte before it. A string or byte block is an <see cref="int"/> length followed by its bytes; the
/// pruned boundary is a presence byte followed by a stored timestamp.
/// </para>
/// <para>
/// The checksum refuses a snapshot whose bytes changed in storage. Without it, a changed value
/// inside an item or a record passes every structural check and the chain resumes with wrong numbers.
/// </para>
/// <para>
/// Any change to this layout bumps <see cref="CurrentFormatVersion"/>; a read rejects every other
/// version and never converts an older snapshot.
/// </para>
/// </remarks>
/// <param name="FormatVersion">Version of this layout.</param>
/// <param name="RootLineage">The root hub's identity.</param>
/// <param name="ResultShape">Name and members of the item type the root's items were written from.</param>
/// <param name="PrunedThrough">Newest timestamp the root has pruned, which later input may not predate.</param>
/// <param name="Items">The root's cached items, in the root's own encoding.</param>
/// <param name="Records">One record per subscribed hub, nearest the root first.</param>
internal sealed record ChainSnapshot(
    byte FormatVersion,
    string RootLineage,
    string ResultShape,
    DateTime? PrunedThrough,
    byte[] Items,
    IReadOnlyList<ChainSnapshot.Record> Records)
{
    /// <summary>
    /// Current layout version.
    /// </summary>
    internal const byte CurrentFormatVersion = 4;

    private const int ChecksumLength = SHA256.HashSizeInBytes;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static ReadOnlySpan<byte> Magic => "FQHS"u8;

    /// <summary>
    /// Encodes the snapshot.
    /// </summary>
    /// <returns>The encoded snapshot.</returns>
    internal byte[] Write()
    {
        byte[] rootLineage = StrictUtf8.GetBytes(RootLineage);
        byte[] resultShape = StrictUtf8.GetBytes(ResultShape);
        byte[][] lineages = [.. Records.Select(static r => StrictUtf8.GetBytes(r.Lineage))];

        // sized up front, so the snapshot is written once into its final array
        long length = Magic.Length + 1
            + BlockLength(rootLineage) + BlockLength(resultShape)
            + 1 + (PrunedThrough is null ? 0 : sizeof(long))
            + BlockLength(Items) + sizeof(int)
            + ChecksumLength;

        for (int i = 0; i < Records.Count; i++)
        {
            length += BlockLength(lineages[i]) + BlockLength(Records[i].Bytes);
        }

        byte[] snapshot = new byte[length];
        Writer writer = new(snapshot);

        writer.Put(Magic);
        writer.PutByte(FormatVersion);
        writer.PutBlock(rootLineage);
        writer.PutBlock(resultShape);
        writer.PutByte(PrunedThrough is null ? (byte)0 : (byte)1);

        if (PrunedThrough is DateTime prunedThrough)
        {
            writer.PutInt64(SnapshotCodec.ToStored(prunedThrough));
        }

        writer.PutBlock(Items);
        writer.PutInt32(Records.Count);

        for (int i = 0; i < Records.Count; i++)
        {
            writer.PutBlock(lineages[i]);
            writer.PutBlock(Records[i].Bytes);
        }

        SHA256.HashData(snapshot.AsSpan(..^ChecksumLength), snapshot.AsSpan(^ChecksumLength..));
        return snapshot;
    }

    /// <summary>
    /// Appends the checksum of an encoded body.
    /// </summary>
    /// <param name="body">Every byte of the snapshot before the checksum.</param>
    /// <returns>The body followed by its checksum.</returns>
    internal static byte[] Seal(ReadOnlySpan<byte> body)
    {
        byte[] sealedSnapshot = new byte[body.Length + ChecksumLength];
        body.CopyTo(sealedSnapshot);
        SHA256.HashData(body, sealedSnapshot.AsSpan(body.Length));
        return sealedSnapshot;
    }

    /// <summary>
    /// Decodes a snapshot written by <see cref="Write"/>.
    /// </summary>
    /// <param name="snapshot">Encoded snapshot.</param>
    /// <returns>The decoded snapshot.</returns>
    /// <exception cref="InvalidDataException">
    /// The input is not a snapshot, has another format version, does not match its checksum,
    /// or is shorter or longer than its layout.
    /// </exception>
    internal static ChainSnapshot Read(ReadOnlySpan<byte> snapshot)
    {
        View view = Open(snapshot);
        List<Record> records = new(view.Records.Count);

        foreach ((string lineage, Range bytes) in view.Records)
        {
            records.Add(new Record(lineage, view.Body[bytes].ToArray()));
        }

        return new ChainSnapshot(
            view.FormatVersion, view.RootLineage, view.ResultShape, view.PrunedThrough, view.Items.ToArray(), records);
    }

    /// <summary>
    /// Checks and decodes a snapshot written by <see cref="Write"/>, leaving its items and records
    /// in the input rather than copying them.
    /// </summary>
    /// <param name="snapshot">Encoded snapshot.</param>
    /// <returns>The decoded snapshot, valid while the input is.</returns>
    /// <exception cref="InvalidDataException">
    /// The input is not a snapshot, has another format version, does not match its checksum,
    /// or is shorter or longer than its layout.
    /// </exception>
    internal static View Open(ReadOnlySpan<byte> snapshot)
    {
        if (snapshot.Length < Magic.Length + 1 || !snapshot[..Magic.Length].SequenceEqual(Magic))
        {
            throw new InvalidDataException("Input is not a stream hub snapshot.");
        }

        // the version comes before the checksum: where the checksum sits belongs to the version's layout
        byte version = snapshot[Magic.Length];

        if (version != CurrentFormatVersion)
        {
            throw new InvalidDataException(
                $"Snapshot format {version} is not supported; expected {CurrentFormatVersion}.");
        }

        if (snapshot.Length < Magic.Length + 1 + ChecksumLength)
        {
            throw new InvalidDataException("Snapshot is shorter than its layout.");
        }

        ReadOnlySpan<byte> body = snapshot[..^ChecksumLength];
        Span<byte> checksum = stackalloc byte[ChecksumLength];
        SHA256.HashData(body, checksum);

        if (!checksum.SequenceEqual(snapshot[^ChecksumLength..]))
        {
            throw new InvalidDataException("Snapshot does not match its checksum; it changed after it was captured.");
        }

        Reader reader = new(body);
        reader.Take(Magic.Length + 1);

        string rootLineage = reader.TakeString();
        string resultShape = reader.TakeString();

        DateTime? prunedThrough = reader.Take(1)[0] switch {
            0 => null,
            1 => SnapshotCodec.FromStored(BinaryPrimitives.ReadInt64LittleEndian(reader.Take(sizeof(long)))),
            _ => throw new InvalidDataException("Snapshot pruned boundary flag is not 0 or 1.")
        };

        ReadOnlySpan<byte> items = reader.TakeBlock();
        int count = BinaryPrimitives.ReadInt32LittleEndian(reader.Take(sizeof(int)));

        if (count < 0)
        {
            throw new InvalidDataException("Snapshot record count is negative.");
        }

        // each record takes at least its two lengths, so a count the bytes cannot hold fails here
        List<(string Lineage, Range Bytes)> records = [];
        for (int i = 0; i < count; i++)
        {
            string lineage = reader.TakeString();
            records.Add((lineage, reader.TakeBlockRange()));
        }

        if (!reader.IsAtEnd)
        {
            throw new InvalidDataException("Snapshot is longer than its layout.");
        }

        return new View(version, rootLineage, resultShape, prunedThrough, items, records, body);
    }

    /// <summary>
    /// A decoded snapshot whose items and records stay in the input.
    /// </summary>
    /// <param name="FormatVersion">Version of the layout.</param>
    /// <param name="RootLineage">The root hub's identity.</param>
    /// <param name="ResultShape">Name and members of the item type the root's items were written from.</param>
    /// <param name="PrunedThrough">Newest timestamp the root has pruned.</param>
    /// <param name="Items">The root's cached items, in the root's own encoding.</param>
    /// <param name="Records">Each subscribed hub's lineage and where its record sits in <paramref name="Body"/>.</param>
    /// <param name="Body">Every byte of the snapshot before its checksum.</param>
    internal readonly ref struct View(
        byte FormatVersion,
        string RootLineage,
        string ResultShape,
        DateTime? PrunedThrough,
        ReadOnlySpan<byte> Items,
        IReadOnlyList<(string Lineage, Range Bytes)> Records,
        ReadOnlySpan<byte> Body)
    {
        internal byte FormatVersion { get; } = FormatVersion;

        internal string RootLineage { get; } = RootLineage;

        internal string ResultShape { get; } = ResultShape;

        internal DateTime? PrunedThrough { get; } = PrunedThrough;

        internal ReadOnlySpan<byte> Items { get; } = Items;

        internal IReadOnlyList<(string Lineage, Range Bytes)> Records { get; } = Records;

        internal ReadOnlySpan<byte> Body { get; } = Body;
    }

    /// <summary>
    /// A subscribed hub's record.
    /// </summary>
    /// <param name="Lineage">The hub's identity, after the identities of the hubs it is chained after.</param>
    /// <param name="Bytes">The hub's prune boundary, in its own versioned encoding.</param>
    internal sealed record Record(string Lineage, byte[] Bytes);

    private static long BlockLength(byte[] block) => sizeof(int) + (long)block.Length;

    /// <summary>
    /// Writes the layout's parts in order into an array sized for them.
    /// </summary>
    /// <param name="output">The snapshot's array.</param>
    private ref struct Writer(Span<byte> output)
    {
        private readonly Span<byte> _output = output;
        private int _position;

        internal void PutByte(byte value) => _output[_position++] = value;

        internal void Put(scoped ReadOnlySpan<byte> bytes)
        {
            bytes.CopyTo(_output[_position..]);
            _position += bytes.Length;
        }

        internal void PutInt32(int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(_output[_position..], value);
            _position += sizeof(int);
        }

        internal void PutInt64(long value)
        {
            BinaryPrimitives.WriteInt64LittleEndian(_output[_position..], value);
            _position += sizeof(long);
        }

        internal void PutBlock(scoped ReadOnlySpan<byte> block)
        {
            PutInt32(block.Length);
            Put(block);
        }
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

        internal Range TakeBlockRange()
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(Take(sizeof(int)));
            int start = _position;
            _ = Take(length);
            return start..(start + length);
        }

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
