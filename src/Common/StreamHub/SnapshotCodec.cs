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
    /// Reads a flag written by <see cref="BinaryWriter.Write(bool)"/>, which writes 0 or 1.
    /// </summary>
    /// <remarks>
    /// <see cref="BinaryReader.ReadBoolean"/> takes any other byte as <c>true</c>, so a changed
    /// byte would restore as a flag no hub ever wrote.
    /// </remarks>
    /// <param name="reader">Record reader.</param>
    /// <returns>The flag.</returns>
    /// <exception cref="InvalidDataException">The byte is not 0 or 1.</exception>
    internal static bool ReadFlag(BinaryReader reader)
        => reader.ReadByte() switch {
            0 => false,
            1 => true,
            byte other => throw new InvalidDataException($"Snapshot flag byte {other} is not 0 or 1.")
        };

    /// <summary>
    /// Reads a counter, which is never negative.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>The counter.</returns>
    /// <exception cref="InvalidDataException">The counter is negative.</exception>
    internal static int ReadCount(BinaryReader reader)
    {
        int count = reader.ReadInt32();

        return count >= 0
            ? count
            : throw new InvalidDataException($"Snapshot counter {count} is negative.");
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

    /// <summary>
    /// Writes a window's count, then its items, oldest first.
    /// </summary>
    /// <typeparam name="T">Item type.</typeparam>
    /// <param name="writer">Record writer.</param>
    /// <param name="window">Window to write.</param>
    /// <param name="write">Writes one item.</param>
    internal static void WriteWindow<T>(BinaryWriter writer, IReadOnlyCollection<T> window, Action<BinaryWriter, T> write)
    {
        writer.Write(window.Count);

        foreach (T item in window)
        {
            write(writer, item);
        }
    }

    /// <summary>
    /// Reads a window written by <see cref="WriteWindow"/>.
    /// </summary>
    /// <typeparam name="T">Item type.</typeparam>
    /// <param name="reader">Record reader.</param>
    /// <param name="capacity">Most items the window holds.</param>
    /// <param name="read">Reads one item.</param>
    /// <returns>The items, oldest first.</returns>
    /// <exception cref="InvalidDataException">The count is negative or above <paramref name="capacity"/>.</exception>
    internal static T[] ReadWindow<T>(BinaryReader reader, int capacity, Func<BinaryReader, T> read)
    {
        int count = reader.ReadInt32();

        if (count < 0 || count > capacity)
        {
            throw new InvalidDataException($"Window count {count} is out of range; the window holds at most {capacity}.");
        }

        T[] items = new T[count];

        for (int i = 0; i < count; i++)
        {
            items[i] = read(reader);
        }

        return items;
    }

    /// <summary>
    /// Writes a window of values, as <see cref="WriteWindow"/> does.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    /// <param name="window">Window to write.</param>
    internal static void WriteWindow(BinaryWriter writer, IReadOnlyCollection<double> window)
        => WriteWindow(writer, window, static (w, v) => w.Write(v));

    /// <summary>
    /// Reads a window of values written by <see cref="WriteWindow(BinaryWriter, IReadOnlyCollection{double})"/>.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <param name="capacity">Most values the window holds.</param>
    /// <returns>The values, oldest first.</returns>
    /// <exception cref="InvalidDataException">The count is negative or above <paramref name="capacity"/>.</exception>
    internal static double[] ReadWindow(BinaryReader reader, int capacity)
        => ReadWindow(reader, capacity, static r => r.ReadDouble());

    /// <summary>
    /// Replaces a window's items.
    /// </summary>
    /// <typeparam name="T">Item type.</typeparam>
    /// <param name="window">Window to fill.</param>
    /// <param name="items">Items, oldest first.</param>
    internal static void LoadWindow<T>(Queue<T> window, T[] items)
    {
        window.Clear();

        foreach (T item in items)
        {
            window.Enqueue(item);
        }
    }

    /// <summary>
    /// Replaces a rolling window's items.
    /// </summary>
    /// <typeparam name="T">Item type.</typeparam>
    /// <param name="window">Window to fill.</param>
    /// <param name="items">Items, oldest first.</param>
    internal static void LoadWindow<T>(RollingWindow<T> window, T[] items)
    {
        window.Clear();

        foreach (T item in items)
        {
            window.Add(item);
        }
    }
}
