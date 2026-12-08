namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Reads and writes a hub's internal state as a version byte followed by raw values.
/// </summary>
/// <remarks>
/// Doubles are written as their exact bit patterns, so a restored state
/// continues bit-for-bit, including NaN.
/// </remarks>
internal static class SnapshotCodec
{
    private const long TicksMask = 0x3FFF_FFFF_FFFF_FFFF;

    /// <summary>
    /// Stores a timestamp as its ticks, with its kind in the top two bits.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="DateTime.ToBinary"/>, a local time keeps its ticks rather than
    /// converting through the current time zone, so it restores bit-exact on any machine.
    /// </remarks>
    /// <param name="timestamp">Timestamp to store.</param>
    /// <returns>The stored value.</returns>
    internal static long ToStored(DateTime timestamp)
        => timestamp.Ticks | ((long)timestamp.Kind << 62);

    /// <summary>
    /// Reads a timestamp written by <see cref="ToStored"/>.
    /// </summary>
    /// <param name="stored">Stored value.</param>
    /// <returns>The timestamp.</returns>
    /// <exception cref="InvalidDataException">The kind or the ticks are out of range.</exception>
    internal static DateTime FromStored(long stored)
    {
        long ticks = stored & TicksMask;
        int kind = (int)((stored >> 62) & 0b11);

        if (kind > (int)DateTimeKind.Local || ticks > DateTime.MaxValue.Ticks)
        {
            throw new InvalidDataException("Snapshot timestamp is out of range.");
        }

        return new DateTime(ticks, (DateTimeKind)kind);
    }

    /// <summary>
    /// Encodes state with a leading version.
    /// </summary>
    /// <param name="version">Hub-specific state version.</param>
    /// <param name="write">Writes the state values.</param>
    /// <returns>The encoded state.</returns>
    internal static byte[] Write(byte version, Action<BinaryWriter> write)
    {
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream))
        {
            writer.Write(version);
            write(writer);
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Decodes state written by <see cref="Write"/>.
    /// </summary>
    /// <param name="state">Encoded state.</param>
    /// <param name="version">The only version the caller can read.</param>
    /// <param name="read">Reads the state values.</param>
    /// <exception cref="InvalidDataException">
    /// The state has another version, or is shorter or longer than the reader expects.
    /// </exception>
    internal static void Read(ReadOnlySpan<byte> state, byte version, Action<BinaryReader> read)
    {
        using MemoryStream stream = new(state.ToArray());
        using BinaryReader reader = new(stream);

        if (stream.Length == 0)
        {
            throw new InvalidDataException("State is empty.");
        }

        byte found = reader.ReadByte();

        if (found != version)
        {
            throw new InvalidDataException(
                $"State version {found} is not supported; expected {version}.");
        }

        try
        {
            read(reader);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("State is shorter than expected.", ex);
        }

        if (stream.Position != stream.Length)
        {
            throw new InvalidDataException("State is longer than expected.");
        }
    }
}
