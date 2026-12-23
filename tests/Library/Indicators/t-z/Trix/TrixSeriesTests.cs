namespace StaticSeries;

[TestClass]
public class TrixSeriesTests : StaticSeriesTestBase
{
    // the seed window is all zeros, so the first change is from a zero EMA
    private static readonly IReadOnlyList<Bar> zeroSeedBars
        = [.. Bars.Take(60).Select(static (b, i) => i < 20
            ? b with { Open = 0, High = 0, Low = 0, Close = 0 }
            : b)];

    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<TrixResult> sut = Bars
            .ToTrix(20);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Ema3 != null).Should().HaveCount(482);
        sut.Where(static x => x.Trix != null).Should().HaveCount(482);

        // sample values
        TrixResult r24 = sut[24];
        r24.Ema3.Should().BeApproximately(214.5486, Money4);
        r24.Trix.Should().BeApproximately(0.005047, Money6);

        TrixResult r67 = sut[67];
        r67.Ema3.Should().BeApproximately(221.7837, Money4);
        r67.Trix.Should().BeApproximately(0.050030, Money6);

        TrixResult r249 = sut[249];
        r249.Ema3.Should().BeApproximately(249.4469, Money4);
        r249.Trix.Should().BeApproximately(0.121781, Money6);

        TrixResult r501 = sut[501];
        r501.Ema3.Should().BeApproximately(263.3216, Money4);
        r501.Trix.Should().BeApproximately(-0.230742, Money6);
    }

    [TestMethod]
    public void UseReusable_ClosePrice_ReturnsExpectedResult()
    {
        IReadOnlyList<TrixResult> sut = Bars
            .Use(CandlePart.Close)
            .ToTrix(20);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Trix != null).Should().HaveCount(482);
    }

    [TestMethod]
    public void Chainee_FromSma_ReturnsExpectedResult()
    {
        IReadOnlyList<TrixResult> sut = Bars
            .ToSma(2)
            .ToTrix(20);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Trix != null).Should().HaveCount(481);
    }

    [TestMethod]
    public void ChainFromResults_ToSma_ReturnsExpectedResult()
    {
        IReadOnlyList<SmaResult> sut = Bars
            .ToTrix(20)
            .ToSma(10);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Sma != null).Should().HaveCount(473);
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<TrixResult> r = BadBars
            .ToTrix(15);

        r.Should().HaveCount(502);
        r.Where(static x => x.Trix is double v && double.IsNaN(v)).Should().BeEmpty();
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<TrixResult> r0 = Nobars
            .ToTrix(5);

        r0.Should().BeEmpty();

        IReadOnlyList<TrixResult> r1 = Onebar
            .ToTrix(5);

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Removed_WithWarmupPeriods_TruncatesResults()
    {
        IReadOnlyList<TrixResult> sut = Bars
            .ToTrix(20)
            .RemoveWarmupPeriods();

        // assertions
        sut.Should().HaveCount(502 - ((3 * 20) + 100));

        TrixResult last = sut[^1];
        last.Ema3.Should().BeApproximately(263.3216, Money4);
        last.Trix.Should().BeApproximately(-0.230742, Money6);
    }

    [TestMethod]
    public void ZeroPriorEma_HasNullTrix()
    {
        IReadOnlyList<TrixResult> sut = zeroSeedBars.ToTrix(14);

        // unchanged at zero, then the first change from zero
        sut[19].Ema3.Should().Be(0);
        sut[19].Trix.Should().BeNull();
        sut[20].Ema3.Should().BePositive();
        sut[20].Trix.Should().BeNull();

        // recovers once the prior value is not zero
        sut.Skip(21).Should().OnlyContain(static x => x.Trix != null && double.IsFinite(x.Trix.Value));
    }

    /// <summary>
    /// bad lookback period
    /// </summary>
    [TestMethod]
    public void Exceptions_InvalidLookback_ThrowsArgumentOutOfRangeException()
        => FluentActions
            .Invoking(static () => Bars.ToTrix(0))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>();
}
