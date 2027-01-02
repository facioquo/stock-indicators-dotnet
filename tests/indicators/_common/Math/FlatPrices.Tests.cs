namespace Tests.Common;

// A price that holds leaves only rounding in an average or recursion,
// and dividing by that gives a full-scale reading.
[TestClass]
public class FlatPrices : TestBase
{
    // the average of this price rounds to another number over both 14 and 20 periods
    private static readonly List<Quote> flat = TestData.GetFlatRange(115, 200, 231.36m);
    private static readonly List<Quote> other = [.. otherQuotes.OrderBy(static x => x.Date)];

    private static readonly Dictionary<string, (int FirstNull, Func<IEnumerable<double?>> Values)> readings = new() {
        ["Bollinger Bands %B"] = (134, static () => flat.GetBollingerBands(20).Select(static r => r.PercentB)),
        ["Bollinger Bands Z-Score"] = (134, static () => flat.GetBollingerBands(20).Select(static r => r.ZScore)),
        ["CCI"] = (134, static () => flat.GetCci(20).Select(static r => r.Cci)),
        ["Correlation"] = (134, static () => flat.GetCorrelation(other, 20).Select(static r => r.Correlation)),
        ["Correlation, flat second series"] = (134, static () => other.GetCorrelation(flat, 20).Select(static r => r.Correlation)),
        ["Slope R-Squared"] = (128, static () => flat.GetSlope(14).Select(static r => r.RSquared)),
        ["Standard Deviation Z-Score"] = (128, static () => flat.GetStdDev(14).Select(static r => r.ZScore)),
        ["Stochastic RSI"] = (128, static () => flat.GetStochRsi(14, 14, 3, 1).Select(static r => r.StochRsi))
    };

    public static IEnumerable<object[]> Cases => readings.Keys.Select(static k => new object[] { k });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void ReadingIsNull(string reading)
    {
        (int first, Func<IEnumerable<double?>> values) = readings[reading];
        List<double?> sut = [.. values()];

        sut[first - 2].Should().NotBeNull();
        sut.Skip(first).Take(315 - first).Should().OnlyContain(static v => v == null);
        sut[315].Should().NotBeNull();
    }

    [TestMethod]
    public void AverageIsThePrice()
    {
        const double price = 231.36;

        flat.GetBollingerBands(20).Skip(134).Take(181)
            .Should().OnlyContain(static r => r.Sma == price && r.UpperBand == price && r.LowerBand == price);
        flat.GetStdDev(14).Skip(128).Take(187)
            .Should().OnlyContain(static r => r.Mean == price && r.StdDev == 0);
        flat.GetStdDev(20).Skip(134).Take(181)
            .Should().OnlyContain(static r => r.Mean == price && r.StdDev == 0);
    }

    [TestMethod]
    public void RsiHolds()
    {
        foreach (int lookbackPeriods in (int[])[2, 3, 14])
        {
            List<RsiResult> sut = [.. flat.GetRsi(lookbackPeriods)];

            sut[115].Rsi.Should().NotBeNull();
            sut.Skip(116).Take(199).Should().OnlyContain(x => x.Rsi == sut[115].Rsi);
            sut[315].Rsi.Should().NotBe(sut[115].Rsi);
        }

        // one period has no prior average to hold
        flat.GetRsi(1).Skip(116).Take(199).Should().OnlyContain(static x => x.Rsi == null);
    }

    [TestMethod]
    [DataRow(0.7)]
    [DataRow(3)]
    public void CycleIndicatorsKeepPriceScale(double scale)
    {
        List<Quote> scaled = Scale(flat, (decimal)scale);

        List<HtlResult> htl = [.. flat.GetHtTrendline()];
        List<HtlResult> htlScaled = [.. scaled.GetHtTrendline()];
        List<MamaResult> mama = [.. flat.GetMama()];
        List<MamaResult> mamaScaled = [.. scaled.GetMama()];

        for (int i = 0; i < flat.Count; i++)
        {
            htlScaled[i].DcPeriods.Should().Be(htl[i].DcPeriods);
            (htlScaled[i].Trendline / scale).Should().BeApproximately(htl[i].Trendline, 1e-9);

            if (mama[i].Mama != null)
            {
                (mamaScaled[i].Mama / scale).Should().BeApproximately(mama[i].Mama, 1e-9);
                (mamaScaled[i].Fama / scale).Should().BeApproximately(mama[i].Fama, 1e-9);
            }
        }
    }

    [TestMethod]
    [DataRow(60)]
    [DataRow(108)]
    [DataRow(200)]
    [DataRow(310)]
    public void TrendHolds(int start)
    {
        // long enough for the bands to round to the price, then a bar that moves but closes unchanged
        const int count = 1200;
        int end = start + count;

        List<Quote> bars = [.. longishQuotes.OrderBy(static x => x.Date).Take(end + 1)];
        decimal price = bars[start - 1].Close;

        for (int i = start; i < end; i++)
        {
            bars[i] = Bar(bars[i], price, price, price);
        }

        bars[end] = Bar(bars[end], price + 0.01m, price - 0.02m, price);

        List<SuperTrendResult> super = [.. bars.GetSuperTrend()];
        bool isBullish = super[start - 1].LowerBand != null;
        super.Skip(start).Count(r => (r.LowerBand != null) != isBullish).Should().Be(0);

        foreach (EndType endType in Enum.GetValues<EndType>())
        {
            List<AtrStopResult> stop = [.. bars.GetAtrStop(endType: endType)];
            isBullish = stop[start - 1].SellStop != null;
            stop.Skip(start).Count(r => (r.SellStop != null) != isBullish).Should().Be(0);
        }
    }

    [TestMethod]
    public void TrendHoldsWithoutRange()
    {
        // ATR is exactly zero when the price never moves
        List<Quote> never = TestData.GetFlatRange(0, 502, 100);

        never.GetSuperTrend(2).Skip(2).Should().OnlyContain(static r => r.LowerBand != null);
        never.GetAtrStop(2).Skip(2).Should().OnlyContain(static r => r.SellStop != null);
    }

    private static List<Quote> Scale(IEnumerable<Quote> bars, decimal scale)
        => [.. bars.Select(q => Bar(q, q.High * scale, q.Low * scale, q.Close * scale))];

    private static Quote Bar(Quote q, decimal high, decimal low, decimal close)
        => new() { Date = q.Date, Open = close, High = high, Low = low, Close = close, Volume = q.Volume };
}
