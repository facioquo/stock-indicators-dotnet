using System.Buffers.Binary;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Reads and writes the result columns of a buffer list snapshot, which the source generator lays out:
/// one block per result member, each value at <c>offset + (index * width)</c>, little-endian.
/// A nullable member adds a bitmap block, one bit per result, set where the result holds a value.
/// </summary>
internal static class SnapshotColumns
{
    /// <summary>
    /// Bytes in a nullable member's bitmap.
    /// </summary>
    /// <param name="count">Number of results.</param>
    /// <returns>The bitmap length.</returns>
    internal static int BitmapLength(int count) => (count + 7) / 8;

    /// <summary>
    /// Marks the result at <paramref name="index"/> as holding a value.
    /// </summary>
    /// <param name="bitmap">The member's bitmap.</param>
    /// <param name="index">Result index.</param>
    internal static void SetHasValue(Span<byte> bitmap, int index)
        => bitmap[index >> 3] |= (byte)(1 << (index & 7));

    /// <summary>
    /// Gets whether the result at <paramref name="index"/> holds a value.
    /// </summary>
    /// <param name="bitmap">The member's bitmap.</param>
    /// <param name="index">Result index.</param>
    /// <returns><c>true</c> when it holds a value.</returns>
    internal static bool HasValue(ReadOnlySpan<byte> bitmap, int index)
        => (bitmap[index >> 3] & (1 << (index & 7))) != 0;

    /// <summary>
    /// Checks that no bit is set past the last result, which a capture never writes.
    /// </summary>
    /// <param name="bitmap">The member's bitmap.</param>
    /// <param name="count">Number of results.</param>
    /// <exception cref="InvalidDataException">A bit past the last result is set.</exception>
    internal static void ThrowIfPaddingSet(ReadOnlySpan<byte> bitmap, int count)
    {
        int used = count & 7;

        if (used != 0 && (bitmap[^1] >> used) != 0)
        {
            throw new InvalidDataException("Snapshot result bitmap marks a value past the last result.");
        }
    }

    internal static void WriteTimestamp(Span<byte> column, int index, DateTime value)
        => BinaryPrimitives.WriteInt64LittleEndian(column[(index * sizeof(long))..], SnapshotCodec.ToStored(value));

    internal static DateTime ReadTimestamp(ReadOnlySpan<byte> column, int index)
        => SnapshotCodec.FromStored(BinaryPrimitives.ReadInt64LittleEndian(column[(index * sizeof(long))..]));

    internal static void WriteDouble(Span<byte> column, int index, double value)
        => BinaryPrimitives.WriteDoubleLittleEndian(column[(index * sizeof(double))..], value);

    /// <summary>
    /// Reads a result value, which is never NaN: a result holds null where a value is incalculable.
    /// </summary>
    /// <param name="column">The member's value block.</param>
    /// <param name="index">Result index.</param>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidDataException">The value is NaN.</exception>
    internal static double ReadDouble(ReadOnlySpan<byte> column, int index)
    {
        double value = BinaryPrimitives.ReadDoubleLittleEndian(column[(index * sizeof(double))..]);

        return double.IsNaN(value)
            ? throw new InvalidDataException("Snapshot result value is NaN, which a result never holds.")
            : value;
    }

    internal static void WriteInt32(Span<byte> column, int index, int value)
        => BinaryPrimitives.WriteInt32LittleEndian(column[(index * sizeof(int))..], value);

    internal static int ReadInt32(ReadOnlySpan<byte> column, int index)
        => BinaryPrimitives.ReadInt32LittleEndian(column[(index * sizeof(int))..]);

    internal static void WriteInt64(Span<byte> column, int index, long value)
        => BinaryPrimitives.WriteInt64LittleEndian(column[(index * sizeof(long))..], value);

    internal static long ReadInt64(ReadOnlySpan<byte> column, int index)
        => BinaryPrimitives.ReadInt64LittleEndian(column[(index * sizeof(long))..]);

    internal static void WriteDecimal(Span<byte> column, int index, decimal value)
        => SnapshotItems.WriteDecimal(column[(index * sizeof(decimal))..], value);

    internal static decimal ReadDecimal(ReadOnlySpan<byte> column, int index)
        => SnapshotItems.ReadDecimal(column[(index * sizeof(decimal))..]);

    /// <summary>
    /// Reads a decimal from list state, written as <see cref="BinaryWriter.Write(decimal)"/> writes it.
    /// </summary>
    /// <param name="reader">State reader.</param>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidDataException">The value is out of range.</exception>
    internal static decimal ReadDecimal(BinaryReader reader)
    {
        Span<byte> bytes = stackalloc byte[sizeof(decimal)];
        reader.BaseStream.ReadExactly(bytes);
        return SnapshotItems.ReadDecimal(bytes);
    }

    internal static void WriteBoolean(Span<byte> column, int index, bool value)
        => column[index] = value ? (byte)1 : (byte)0;

    /// <summary>
    /// Reads a flag written as 0 or 1.
    /// </summary>
    /// <param name="column">The member's value block.</param>
    /// <param name="index">Result index.</param>
    /// <returns>The flag.</returns>
    /// <exception cref="InvalidDataException">The byte is neither 0 nor 1.</exception>
    internal static bool ReadBoolean(ReadOnlySpan<byte> column, int index) => column[index] switch {
        0 => false,
        1 => true,
        _ => throw new InvalidDataException("Snapshot result flag is not 0 or 1.")
    };
}
