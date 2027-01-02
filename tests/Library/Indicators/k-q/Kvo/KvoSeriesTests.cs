namespace StaticSeries;

[TestClass]
public class KvoSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<KvoResult> sut =
            Bars.ToKvo();

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Oscillator != null).Should().HaveCount(446);
        sut.Where(static x => x.Signal != null).Should().HaveCount(434);

        // sample values
        KvoResult r55 = sut[55];
        r55.Oscillator.Should().BeNull();
        r55.Signal.Should().BeNull();

        KvoResult r56 = sut[56];
        r56.Oscillator.Should().BeApproximately(-2138454001, 0.5);
        r56.Signal.Should().BeNull();

        KvoResult r57 = sut[57];
        r57.Oscillator.Should().BeApproximately(-2265495450, 0.5);
        r57.Signal.Should().BeNull();

        KvoResult r68 = sut[68];
        r68.Oscillator.Should().BeApproximately(-1241548491, 0.5);
        r68.Signal.Should().BeApproximately(-1489659254, 0.5);

        KvoResult r149 = sut[149];
        r149.Oscillator.Should().BeApproximately(-62800843, 0.5);
        r149.Signal.Should().BeApproximately(-18678832, 0.5);

        KvoResult r249 = sut[249];
        r249.Oscillator.Should().BeApproximately(-51541005, 0.5);
        r249.Signal.Should().BeApproximately(135207969, 0.5);

        KvoResult r501 = sut[501];
        r501.Oscillator.Should().BeApproximately(-539224047, 0.5);
        r501.Signal.Should().BeApproximately(-1548306127, 0.5);
    }

    [TestMethod]
    public void ChainFromResults_ToSma_ReturnsExpectedResult()
    {
        IReadOnlyList<SmaResult> sut = Bars
            .ToKvo()
            .ToSma(10);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Sma != null).Should().HaveCount(437);
    }

    [TestMethod]
    public void EqualPrices_WithDecimalPlaces_TieAsWholeNumbersDo()
    {
        // doubles hold whole prices and their sums exactly, and the scale of prices doesn't change KVO
        IReadOnlyList<KvoResult> whole = LongestBars
            .Select(static b => b with { High = b.High * 10000, Low = b.Low * 10000, Close = b.Close * 10000 })
            .ToList()
            .ToKvo();

        IReadOnlyList<KvoResult> sut = LongestBars.ToKvo();

        for (int i = 0; i < sut.Count; i++)
        {
            sut[i].Oscillator.Should().BeApproximately(whole[i].Oscillator, Money2);
            sut[i].Signal.Should().BeApproximately(whole[i].Signal, Money2);
        }

        LongestBars.ToKvoList().IsExactly(sut);
        LongestBars.ToKvoHub().Results.IsExactly(sut);
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<KvoResult> r = BadBars
            .ToKvo();

        r.Should().HaveCount(502);
        r.Where(static x => x.Oscillator is double v && double.IsNaN(v)).Should().BeEmpty();
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<KvoResult> r0 = Nobars
            .ToKvo();

        r0.Should().BeEmpty();

        IReadOnlyList<KvoResult> r1 = Onebar
            .ToKvo();

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Removed_WithWarmupPeriods_TruncatesResults()
    {
        IReadOnlyList<KvoResult> sut = Bars
            .ToKvo()
            .RemoveWarmupPeriods();

        // assertions
        sut.Should().HaveCount(502 - (55 + 150));

        KvoResult last = sut[^1];
        last.Oscillator.Should().BeApproximately(-539224047, 0.5);
        last.Signal.Should().BeApproximately(-1548306127, 0.5);
    }

    [TestMethod]
    public void Exceptions_InvalidLookback_ThrowsArgumentOutOfRangeException()
    {
        // bad fast period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToKvo(2));

        // bad slow period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToKvo(20, 20));

        // bad signal period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToKvo(34, 55, 0));
    }
}
