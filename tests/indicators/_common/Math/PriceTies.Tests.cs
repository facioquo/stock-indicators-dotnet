namespace Tests.Common;

// Price sums that are equal in decimal can differ in the last bit as double.
[TestClass]
public class PriceTies : TestBase
{
    // doubles hold whole prices and their sums exactly, and the scale of prices doesn't change these readings
    private static readonly List<Quote> history = [.. longestQuotes];
    private static readonly List<Quote> whole = [.. history.Select(static q => new Quote {
        Date = q.Date,
        Open = q.Open * 10000,
        High = q.High * 10000,
        Low = q.Low * 10000,
        Close = q.Close * 10000,
        Volume = q.Volume
    })];

    private static readonly Dictionary<string, Func<List<Quote>, IEnumerable<double?>>> readings = new() {
        ["ADX"] = static q => q.GetAdx().Select(static r => r.Adx),
        ["CCI"] = static q => q.GetCci(2).Select(static r => r.Cci),
        ["KVO"] = static q => q.GetKvo().Select(static r => r.Oscillator),
        ["MFI"] = static q => q.GetMfi().Select(static r => r.Mfi)
    };

    public static IEnumerable<object[]> Cases => readings.Keys.Select(static k => new object[] { k });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void DecimalPricesTieAsWholeNumbersDo(string reading)
    {
        List<double?> expected = [.. readings[reading](whole)];
        List<double?> sut = [.. readings[reading](history)];
        double tolerance = reading == "KVO" ? 0.01 : 1e-6;

        for (int i = 0; i < sut.Count; i++)
        {
            sut[i].Should().BeApproximately(expected[i], tolerance);
        }
    }

    [TestMethod]
    public void EqualTypicalPrices()
    {
        List<Quote> bars = Alternate((90.60m, 89.25m, 89.82m), (90.70m, 89.23m, 89.74m));

        bars.GetMfi(14).Should().OnlyContain(static r => r.Mfi == null);
        bars.GetCci(20).Should().OnlyContain(static r => r.Cci == null);
    }

    [TestMethod]
    public void EqualHighAndLowMoves()
    {
        List<Quote> bars = Alternate((1207.43m, 1197.15m, 1200m), (1210.50m, 1194.08m, 1200m));

        bars.GetAdx(14).Skip(14).Should().OnlyContain(static r => r.Pdi == 0 && r.Mdi == 0 && r.Dx == 0);
    }

    [TestMethod]
    public void CloseAtMidpoint()
    {
        // the average of this high and low rounds to just above the close
        List<Quote> bars = Alternate((100.06m, 99.98m, 100.02m), (100.06m, 99.98m, 100.02m));

        bars.GetSuperTrend().ElementAt(10).LowerBand.Should().NotBeNull();
    }

    [TestMethod]
    public void ComparePriceSums()
    {
        Numerix.ComparePriceSums(0.1 + 0.2, 0.3).Should().Be(0);
        Numerix.ComparePriceSums(100.00000000001, 100).Should().Be(1);
        Numerix.ComparePriceSums(100, 100.00000000001).Should().Be(-1);
        Numerix.ComparePriceSums(double.NaN, 1).Should().Be(0);
        Numerix.ComparePriceSums(1, double.NaN).Should().Be(0);
    }

    private static List<Quote> Alternate(
        (decimal High, decimal Low, decimal Close) even,
        (decimal High, decimal Low, decimal Close) odd)
        => [.. quotes.OrderBy(static q => q.Date).Select((q, i) => new Quote {
            Date = q.Date,
            Open = q.Open,
            High = i % 2 == 0 ? even.High : odd.High,
            Low = i % 2 == 0 ? even.Low : odd.Low,
            Close = i % 2 == 0 ? even.Close : odd.Close,
            Volume = q.Volume
        })];
}
