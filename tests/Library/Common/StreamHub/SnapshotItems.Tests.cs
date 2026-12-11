using System.Buffers.Binary;

namespace Observables;

[TestClass]
public class SnapshotItemsTests : TestBase
{
    private const string Limit = "the test limit";

    private static readonly DateTime Start = new(2024, 3, 31, 2, 30, 15, DateTimeKind.Local);

    [TestMethod]
    public void Bars_RoundTrip_KeepEveryValueBitExact()
    {
        // equal decimals can differ in scale, and a timestamp in its kind; both must come back as written
        IBar[] bars = [
            new Bar(Start, 1.10m, 1.2m, 0.9000m, 1.1m, 1_000_000m),
            new Bar(Start.AddMinutes(1), decimal.MaxValue, decimal.MinValue, -0.0000000001m, 0m, 0.5m),
            new CustomBar(DateTime.SpecifyKind(Start.AddMinutes(2), DateTimeKind.Utc), 2, 3, 1, 2.5m, 42)
        ];

        byte[] encoded = SnapshotItems.WriteBars(bars);
        IBar[] read = SnapshotItems.ReadBars(encoded, bars.Length, Limit);

        encoded.Should().HaveCount(sizeof(int) + (bars.Length * SnapshotItems.BarLength));
        read.Should().AllBeOfType<Bar>();

        for (int i = 0; i < bars.Length; i++)
        {
            read[i].Timestamp.Ticks.Should().Be(bars[i].Timestamp.Ticks);
            read[i].Timestamp.Kind.Should().Be(bars[i].Timestamp.Kind);

            decimal[] expected = [bars[i].Open, bars[i].High, bars[i].Low, bars[i].Close, bars[i].Volume];
            decimal[] actual = [read[i].Open, read[i].High, read[i].Low, read[i].Close, read[i].Volume];

            actual.Select(decimal.GetBits).Should().BeEquivalentTo(
                expected.Select(decimal.GetBits), static o => o.WithStrictOrdering());
        }
    }

    [TestMethod]
    public void Bars_Empty_RoundTrip()
        => SnapshotItems.ReadBars(SnapshotItems.WriteBars([]), 0, Limit).Should().BeEmpty();

    [TestMethod]
    public void Bars_Malformed_Throw()
    {
        IBar[] bars = [new Bar(Start, 1, 2, 0.5m, 1.5m, 10), new Bar(Start.AddMinutes(1), 1, 2, 0.5m, 1.5m, 10)];
        byte[] encoded = SnapshotItems.WriteBars(bars);

        byte[] negativeCount = [.. encoded];
        BinaryPrimitives.WriteInt32LittleEndian(negativeCount, -1);

        // a decimal's flags allow only a sign bit and a scale up to 28
        byte[] badScale = [.. encoded];
        BinaryPrimitives.WriteInt32LittleEndian(badScale.AsSpan(sizeof(int) + 8 + 12), 29 << 16);

        // the kind lives in a timestamp's top two bits, and 3 is no kind
        byte[] badKind = [.. encoded];
        BinaryPrimitives.WriteInt64LittleEndian(badKind.AsSpan(sizeof(int)), 3L << 62);

        (string Case, byte[] Bytes, string Message)[] cases = [
            ("empty", [], "*shorter than their count*"),
            ("negative count", negativeCount, "*negative*"),
            ("truncated", encoded[..^1], "*not 2 bars*"),
            ("longer", [.. encoded, 0], "*not 2 bars*"),
            ("decimal scale", badScale, "*decimal*"),
            ("timestamp kind", badKind, "*timestamp*"),
        ];

        foreach ((string label, byte[] bytes, string message) in cases)
        {
            Action read = () => SnapshotItems.ReadBars(bytes, 10, Limit);
            read.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
        }
    }

    [TestMethod]
    public void Bars_MoreThanTheLimit_ThrowBeforeReadingAny()
    {
        // only the count: reading a bar would fail on the missing bytes
        byte[] countOnly = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(countOnly, 3);

        Action read = () => SnapshotItems.ReadBars(countOnly, 2, Limit);

        read.Should().ThrowExactly<InvalidDataException>().WithMessage($"Snapshot holds more items than {Limit}.");
    }

    [TestMethod]
    public void Ticks_RoundTrip_KeepEveryValueAndExecutionId()
    {
        ITradeTick[] ticks = [
            new TradeTick(Start, 101.25m, 300m, "A-1"),
            new TradeTick(Start, 101.250m, 0.001m),
            new TradeTick(Start.AddSeconds(1), 99m, 5m, string.Empty),
            new TradeTick(Start.AddSeconds(2), 100m, 1m, "ü-€-𝄞")
        ];

        ITradeTick[] read = SnapshotItems.ReadTicks(SnapshotItems.WriteTicks(ticks), ticks.Length, Limit);

        read.Should().AllBeOfType<TradeTick>();
        read.Should().Equal(ticks);
        read.Select(static t => decimal.GetBits(t.Price)[3]).Should().Equal(ticks.Select(static t => decimal.GetBits(t.Price)[3]));
        read[1].ExecutionId.Should().BeNull();
        read[2].ExecutionId.Should().BeEmpty();
    }

    [TestMethod]
    public void Ticks_Malformed_Throw()
    {
        ITradeTick[] ticks = [new TradeTick(Start, 100m, 1m, "AB")];
        byte[] encoded = SnapshotItems.WriteTicks(ticks);

        // the execution ID's length follows the timestamp, price, and volume
        const int lengthAt = sizeof(int) + 8 + 32;

        byte[] longId = [.. encoded];
        BinaryPrimitives.WriteInt32LittleEndian(longId.AsSpan(lengthAt), 3);

        byte[] negativeId = [.. encoded];
        BinaryPrimitives.WriteInt32LittleEndian(negativeId.AsSpan(lengthAt), -2);

        byte[] notUtf8 = [.. encoded];
        notUtf8[lengthAt + sizeof(int)] = 0xFF;

        byte[] extraCount = [.. encoded];
        BinaryPrimitives.WriteInt32LittleEndian(extraCount, 2);

        (string Case, byte[] Bytes, string Message)[] cases = [
            ("execution ID past the end", longId, "*execution ID length*"),
            ("negative execution ID length", negativeId, "*execution ID length*"),
            ("execution ID not UTF-8", notUtf8, "*UTF-8*"),
            ("longer", [.. encoded, 0], "*longer*"),
            ("count past the end", extraCount, "*shorter*"),
        ];

        foreach ((string label, byte[] bytes, string message) in cases)
        {
            Action read = () => SnapshotItems.ReadTicks(bytes, 10, Limit);
            read.Should().ThrowExactly<InvalidDataException>(label).WithMessage(message, label);
        }
    }

    private sealed record CustomBar(
        DateTime Timestamp, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume) : IBar
    {
        public double Value => (double)Close;
    }
}
