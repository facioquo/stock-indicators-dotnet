namespace StaticSeries;

[TestClass]
public class AdxSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<AdxResult> sut = Bars.ToAdx();

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Dx != null).Should().HaveCount(488);
        sut.Where(static x => x.Adx != null).Should().HaveCount(475);
        sut.Where(static x => x.Adxr != null).Should().HaveCount(462);

        // sample values
        AdxResult r13 = sut[13];
        r13.Pdi.Should().BeNull();
        r13.Mdi.Should().BeNull();
        r13.Dx.Should().BeNull();
        r13.Adx.Should().BeNull();

        AdxResult r14 = sut[14];
        r14.Pdi.Should().BeApproximately(21.9669, Money4);
        r14.Mdi.Should().BeApproximately(18.5462, Money4);
        r14.Dx.Should().BeApproximately(8.4433, Money4);
        r14.Adx.Should().BeNull();

        AdxResult r19 = sut[19];
        r19.Pdi.Should().BeApproximately(21.0361, Money4);
        r19.Mdi.Should().BeApproximately(25.0124, Money4);
        r19.Dx.Should().BeApproximately(8.6351, Money4);
        r19.Adx.Should().BeNull();

        AdxResult r26 = sut[26];
        r26.Adx.Should().BeNull();

        AdxResult r27 = sut[27];
        r27.Adx.Should().BeApproximately(15.9459, Money4);

        AdxResult r29 = sut[29];
        r29.Pdi.Should().BeApproximately(37.9719, Money4);
        r29.Mdi.Should().BeApproximately(14.1658, Money4);
        r29.Dx.Should().BeApproximately(45.6600, Money4);
        r29.Adx.Should().BeApproximately(19.7949, Money4);

        AdxResult r39 = sut[39];
        r39.Adxr.Should().BeNull();

        AdxResult r40 = sut[40];
        r40.Adxr.Should().BeApproximately(29.1062, Money4);

        AdxResult r41 = sut[41];
        r41.Adxr.Should().BeApproximately(30.6121, Money4);

        AdxResult r248 = sut[248];
        r248.Pdi.Should().BeApproximately(32.3167, Money4);
        r248.Mdi.Should().BeApproximately(18.2471, Money4);
        r248.Dx.Should().BeApproximately(27.8255, Money4);
        r248.Adx.Should().BeApproximately(30.5903, Money4);
        r248.Adxr.Should().BeApproximately(29.1252, Money4);

        AdxResult r501 = sut[501];
        r501.Pdi.Should().BeApproximately(17.7565, Money4);
        r501.Mdi.Should().BeApproximately(31.1510, Money4);
        r501.Dx.Should().BeApproximately(27.3873, Money4);
        r501.Adx.Should().BeApproximately(34.2987, Money4);
        r501.Adxr.Should().BeApproximately(30.5121, Money4);
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(14)]
    [DataRow(20)]
    public void Adxr_AnyLookback_AveragesFirstAndLastAdxOfWindow(int lookbackPeriods)
    {
        IReadOnlyList<AdxResult> sut = Bars.ToAdx(lookbackPeriods);

        // Wilder's worksheet pairs the ADX of Day 41 with the first ADX, on Day 28
        int firstAdx = (2 * lookbackPeriods) - 1;
        int firstAdxr = firstAdx + lookbackPeriods - 1;

        sut.Take(firstAdxr).Should().OnlyContain(static x => x.Adxr == null);

        for (int i = firstAdxr; i < sut.Count; i++)
        {
            sut[i].Adxr.Should().Be((sut[i].Adx + sut[i - lookbackPeriods + 1].Adx) / 2);
        }
    }

    [TestMethod]
    public void Results_AreAlwaysBounded()
    {
        IReadOnlyList<AdxResult> sut = Bars.ToAdx(14);
        sut.IsBetween(static x => x.Pdi, 0, 100);
        sut.IsBetween(static x => x.Mdi, 0, 100);
        sut.IsBetween(static x => x.Dx, 0, 100);
        sut.IsBetween(static x => x.Adx, 0, 100);
        sut.IsBetween(static x => x.Adxr, 0, 100);
    }

    [TestMethod]
    public void ChainFromResults_ToSma_ReturnsExpectedResult()
    {
        IReadOnlyList<SmaResult> sut = Bars
            .ToAdx()
            .ToSma(10);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Sma != null).Should().HaveCount(466);
    }

    [TestMethod]
    public void EqualHighAndLowMoves_HaveNoDirectionalMovement()
    {
        // equal in decimal, but not when calculated in double
        IReadOnlyList<Bar> bars = [.. Bars.Select(static (b, i) => i % 2 == 0
            ? b with { High = 1207.43m, Low = 1197.15m, Close = 1200m }
            : b with { High = 1210.50m, Low = 1194.08m, Close = 1200m })];

        IReadOnlyList<AdxResult> sut = bars.ToAdx(14);

        sut.Skip(14).Should().OnlyContain(static x => x.Pdi == 0 && x.Mdi == 0 && x.Dx == 0);

        bars.ToAdxList(14).IsExactly(sut);
        bars.ToAdxHub(14).Results.IsExactly(sut);
    }

    [TestMethod]
    public void EqualPrices_WithDecimalPlaces_TieAsWholeNumbersDo()
    {
        // doubles hold whole prices and their sums exactly, and the scale of prices doesn't change ADX
        IReadOnlyList<AdxResult> whole = LongestBars
            .Select(static b => b with { High = b.High * 10000, Low = b.Low * 10000, Close = b.Close * 10000 })
            .ToList()
            .ToAdx();

        IReadOnlyList<AdxResult> sut = LongestBars.ToAdx();

        for (int i = 0; i < sut.Count; i++)
        {
            sut[i].Pdi.Should().BeApproximately(whole[i].Pdi, Money8);
            sut[i].Mdi.Should().BeApproximately(whole[i].Mdi, Money8);
            sut[i].Adx.Should().BeApproximately(whole[i].Adx, Money8);
        }

        LongestBars.ToAdxList().IsExactly(sut);
        LongestBars.ToAdxHub().Results.IsExactly(sut);
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<AdxResult> r = BadBars.ToAdx(20);

        r.Should().HaveCount(502);
        r.Where(static x => x.Adx is double v && double.IsNaN(v)).Should().BeEmpty();
    }

    [TestMethod]
    public void BigBarValues_DoesNotFail()
    {
        IReadOnlyList<AdxResult> r = BigBars.ToAdx(200);

        r.Should().HaveCount(1246);
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<AdxResult> r0 = Nobars.ToAdx(5);

        r0.Should().BeEmpty();

        IReadOnlyList<AdxResult> r1 = Onebar.ToAdx(5);

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Issue859_HasInlineNaN_NaNsConverted()
    {
        // bars that produce in-sequence NaN values
        IReadOnlyList<Bar> bars = Data.BarsFromCsv("_issue0859.adx.nan.csv");

        IReadOnlyList<AdxResult> sut = bars.ToAdx();

        sut.Should().HaveCountGreaterThan(0);
        sut.Where(static x => x.Adx is double v && double.IsNaN(v)).Should().BeEmpty();
        sut.Should().HaveCount(595);
    }

    [TestMethod]
    public void Zeroes_WithZeroValues_DoesNotFail()
    {
        IReadOnlyList<AdxResult> r = ZeroesBars.ToAdx();

        r.Where(static x => x.Adx is double v && double.IsNaN(v)).Should().BeEmpty();
        r.Should().HaveCount(200);
    }

    [TestMethod]
    [DataRow(1)]     // moves before the first DX is due
    [DataRow(14)]
    [DataRow(15)]    // moves one period too late for the first DX
    [DataRow(21)]    // moves before the first ADX is due
    [DataRow(28)]
    [DataRow(100)]
    public void FlatStart_ThenMovement_StartsAdxAfterFullDxWindow(int flatBars)
    {
        IReadOnlyList<AdxResult> sut = FlatStart(flatBars, 100).ToAdx(14);

        int firstDx = Math.Max(14, flatBars);
        int firstAdx = firstDx + 13;

        sut.Take(firstDx).Should().OnlyContain(static x => x.Dx == null);
        sut.Skip(firstDx).Should().OnlyContain(static x => x.Dx != null);
        sut.Take(firstAdx).Should().OnlyContain(static x => x.Adx == null);
        sut.Skip(firstAdx).Should().OnlyContain(static x => x.Adx != null);
        sut.Take(firstAdx + 13).Should().OnlyContain(static x => x.Adxr == null);
        sut.Skip(firstAdx + 13).Should().OnlyContain(static x => x.Adxr != null);

        // Wilder's first ADX is the simple average of the first 14 DX values
        double? average = sut.Skip(firstDx).Take(14).Average(static x => x.Dx);
        double? seed = sut[firstAdx].Adx;
        seed.Should().BeApproximately(average, Money12);

        double? next = ((seed * 13) + sut[firstAdx + 1].Dx) / 14;
        sut[firstAdx + 1].Adx.Should().BeApproximately(next, Money12);
    }

    [TestMethod]
    public void ZeroPriceStart_ThenMovement_StartsAdxAfterFullDxWindow()
    {
        IReadOnlyList<AdxResult> sut = FlatStart(100, 0).ToAdx(14);

        sut.Take(113).Should().OnlyContain(static x => x.Adx == null);
        sut.Skip(113).Should().OnlyContain(static x => x.Adx != null);
    }

    [TestMethod]
    public void FlatFromStart_WithoutMovement_HasNoAdx()
        => FlatStart(502, 100).ToAdx(14).Should().OnlyContain(static x => x.Adx == null && x.Dx == null);

    [TestMethod]
    public void Removed_WithWarmupPeriods_TruncatesResults()
    {
        IReadOnlyList<AdxResult> sut = Bars
            .ToAdx()
            .RemoveWarmupPeriods();

        // assertions
        sut.Should().HaveCount(502 - ((2 * 14) + 100));

        AdxResult last = sut[^1];
        last.Pdi.Should().BeApproximately(17.7565, Money4);
        last.Mdi.Should().BeApproximately(31.1510, Money4);
        last.Dx.Should().BeApproximately(27.3873, Money4);
        last.Adx.Should().BeApproximately(34.2987, Money4);
    }

    [TestMethod] // bad lookback period
    public void Exceptions_InvalidLookback_ThrowsArgumentOutOfRangeException()
        => FluentActions
            .Invoking(static () => Bars.ToAdx(1))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>();

    /// <summary>
    /// Gets bars with one unmoving price for the first periods.
    /// </summary>
    internal static IReadOnlyList<Bar> FlatStart(int flatBars, decimal price)
        => [.. Bars.Select((b, i) => i < flatBars
            ? b with { Open = price, High = price, Low = price, Close = price }
            : b)];
}
