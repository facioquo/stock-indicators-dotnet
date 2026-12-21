using System.Buffers.Binary;
using System.Text;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Writes and strictly reads a root hub's bars or trade ticks in a fixed binary layout.
/// </summary>
/// <remarks>
/// <para>
/// Layout, little-endian: the item count, then each item in order. A bar is its stored timestamp
/// followed by its open, high, low, close, and volume; a trade tick is its stored timestamp, price,
/// and volume, then its execution ID as a length and UTF-8 bytes, with a length of -1 for none.
/// A timestamp is written as <see cref="SnapshotCodec.ToStored"/> writes it, and a
/// <see cref="decimal"/> as its four 32-bit parts, so every value restores bit-exact.
/// </para>
/// <para>
/// Unlike JSON, the layout writes no member names and no intermediate text, so a bar takes
/// <see cref="BarLength"/> bytes and encoding writes straight into the snapshot.
/// </para>
/// </remarks>
internal static class SnapshotItems
{
    /// <summary>
    /// Bytes one bar takes.
    /// </summary>
    internal const int BarLength = sizeof(long) + (5 * DecimalLength);

    private const int DecimalLength = 4 * sizeof(int);

    // a tick with no execution ID: timestamp, price, volume, and the -1 length
    private const int MinTickLength = sizeof(long) + (2 * DecimalLength) + sizeof(int);

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Writes bars.
    /// </summary>
    /// <param name="bars">Bars to write, oldest first.</param>
    /// <returns>The encoded bars.</returns>
    internal static byte[] WriteBars(IBar[] bars)
    {
        byte[] encoded = new byte[sizeof(int) + (bars.Length * BarLength)];
        Span<byte> output = encoded;

        BinaryPrimitives.WriteInt32LittleEndian(output, bars.Length);
        output = output[sizeof(int)..];

        foreach (IBar bar in bars)
        {
            BinaryPrimitives.WriteInt64LittleEndian(output, SnapshotCodec.ToStored(bar.Timestamp));
            WriteDecimal(output[8..], bar.Open);
            WriteDecimal(output[24..], bar.High);
            WriteDecimal(output[40..], bar.Low);
            WriteDecimal(output[56..], bar.Close);
            WriteDecimal(output[72..], bar.Volume);
            output = output[BarLength..];
        }

        return encoded;
    }

    /// <summary>
    /// Reads at most <paramref name="maxCount"/> bars written by <see cref="WriteBars"/>.
    /// </summary>
    /// <param name="input">Encoded bars.</param>
    /// <param name="maxCount">Most bars the input may hold; more fail before any bar is built.</param>
    /// <param name="limit">Names the limit for the error, such as "the cache limit of 150".</param>
    /// <returns>The bars, as the built-in <see cref="Bar"/>.</returns>
    /// <exception cref="InvalidDataException">
    /// The count is negative or above <paramref name="maxCount"/>, the input is not exactly that many
    /// bars long, or a value is out of range.
    /// </exception>
    internal static IBar[] ReadBars(ReadOnlySpan<byte> input, int maxCount, string limit)
    {
        int count = ReadCount(ref input, maxCount, limit);

        if ((long)count * BarLength != input.Length)
        {
            throw new InvalidDataException($"Snapshot bars take {input.Length} bytes, not {count} bars.");
        }

        IBar[] bars = new IBar[count];

        for (int i = 0; i < count; i++)
        {
            bars[i] = new Bar(
                ReadTimestamp(input),
                ReadDecimal(input[8..]),
                ReadDecimal(input[24..]),
                ReadDecimal(input[40..]),
                ReadDecimal(input[56..]),
                ReadDecimal(input[72..]));

            input = input[BarLength..];
        }

        return bars;
    }

    /// <summary>
    /// Writes trade ticks.
    /// </summary>
    /// <param name="ticks">Ticks to write, oldest first.</param>
    /// <returns>The encoded ticks.</returns>
    internal static byte[] WriteTicks(ITradeTick[] ticks)
    {
        long length = sizeof(int) + ((long)ticks.Length * MinTickLength);

        foreach (ITradeTick tick in ticks)
        {
            length += tick.ExecutionId is string id ? StrictUtf8.GetByteCount(id) : 0;
        }

        byte[] encoded = new byte[length];
        Span<byte> output = encoded;

        BinaryPrimitives.WriteInt32LittleEndian(output, ticks.Length);
        output = output[sizeof(int)..];

        foreach (ITradeTick tick in ticks)
        {
            BinaryPrimitives.WriteInt64LittleEndian(output, SnapshotCodec.ToStored(tick.Timestamp));
            WriteDecimal(output[8..], tick.Price);
            WriteDecimal(output[24..], tick.Volume);
            output = output[40..];

            if (tick.ExecutionId is string id)
            {
                int written = StrictUtf8.GetBytes(id, output[sizeof(int)..]);
                BinaryPrimitives.WriteInt32LittleEndian(output, written);
                output = output[(sizeof(int) + written)..];
            }
            else
            {
                BinaryPrimitives.WriteInt32LittleEndian(output, -1);
                output = output[sizeof(int)..];
            }
        }

        return encoded;
    }

    /// <summary>
    /// Reads at most <paramref name="maxCount"/> trade ticks written by <see cref="WriteTicks"/>.
    /// </summary>
    /// <param name="input">Encoded ticks.</param>
    /// <param name="maxCount">Most ticks the input may hold; more fail before any tick is built.</param>
    /// <param name="limit">Names the limit for the error, such as "the cache limit of 150".</param>
    /// <returns>The ticks, as the built-in <see cref="TradeTick"/>.</returns>
    /// <exception cref="InvalidDataException">
    /// The count is negative or above <paramref name="maxCount"/>, the input is shorter or longer than
    /// that many ticks, or a value is out of range.
    /// </exception>
    internal static ITradeTick[] ReadTicks(ReadOnlySpan<byte> input, int maxCount, string limit)
    {
        int count = ReadCount(ref input, maxCount, limit);

        if ((long)count * MinTickLength > input.Length)
        {
            throw new InvalidDataException("Snapshot ticks are shorter than their count.");
        }

        ITradeTick[] ticks = new ITradeTick[count];

        for (int i = 0; i < count; i++)
        {
            if (input.Length < MinTickLength)
            {
                throw new InvalidDataException("Snapshot ticks are shorter than their count.");
            }

            DateTime timestamp = ReadTimestamp(input);
            decimal price = ReadDecimal(input[8..]);
            decimal volume = ReadDecimal(input[24..]);
            int idLength = BinaryPrimitives.ReadInt32LittleEndian(input[40..]);
            input = input[MinTickLength..];

            string? executionId = null;

            if (idLength != -1)
            {
                if (idLength < 0 || idLength > input.Length)
                {
                    throw new InvalidDataException("Snapshot tick execution ID length is out of range.");
                }

                try
                {
                    executionId = StrictUtf8.GetString(input[..idLength]);
                }
                catch (DecoderFallbackException ex)
                {
                    throw new InvalidDataException("Snapshot tick execution ID is not UTF-8.", ex);
                }

                input = input[idLength..];
            }

            ticks[i] = new TradeTick(timestamp, price, volume, executionId);
        }

        if (!input.IsEmpty)
        {
            throw new InvalidDataException("Snapshot ticks are longer than their count.");
        }

        return ticks;
    }

    private static int ReadCount(ref ReadOnlySpan<byte> input, int maxCount, string limit)
    {
        if (input.Length < sizeof(int))
        {
            throw new InvalidDataException("Snapshot items are shorter than their count.");
        }

        int count = BinaryPrimitives.ReadInt32LittleEndian(input);
        input = input[sizeof(int)..];

        return count < 0
            ? throw new InvalidDataException("Snapshot item count is negative.")
            : count > maxCount
            ? throw new InvalidDataException($"Snapshot holds more items than {limit}.")
            : count;
    }

    private static DateTime ReadTimestamp(ReadOnlySpan<byte> input)
        => SnapshotCodec.FromStored(BinaryPrimitives.ReadInt64LittleEndian(input));

    internal static void WriteDecimal(Span<byte> output, decimal value)
    {
        Span<int> parts = stackalloc int[4];
        decimal.GetBits(value, parts);

        for (int i = 0; i < parts.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(output[(i * sizeof(int))..], parts[i]);
        }
    }

    internal static decimal ReadDecimal(ReadOnlySpan<byte> input)
    {
        Span<int> parts = stackalloc int[4];

        for (int i = 0; i < parts.Length; i++)
        {
            parts[i] = BinaryPrimitives.ReadInt32LittleEndian(input[(i * sizeof(int))..]);
        }

        try
        {
            return new decimal(parts);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException("Snapshot decimal value is out of range.", ex);
        }
    }
}
