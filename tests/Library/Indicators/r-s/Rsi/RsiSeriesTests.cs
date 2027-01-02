namespace StaticSeries;

[TestClass]
public class RsiSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<RsiResult> sut = Bars
            .ToRsi();

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Rsi != null).Should().HaveCount(488);

        // sample values
        sut[13].Rsi.Should().BeNull();
        sut[14].Rsi.Should().BeApproximately(62.0541, Money4);
        sut[249].Rsi.Should().BeApproximately(70.9368, Money4);
        sut[501].Rsi.Should().BeApproximately(42.0773, Money4);
    }

    [TestMethod]
    public void Results_WithAnyInput_AreAlwaysBounded()
    {
        IReadOnlyList<RsiResult> sut = Bars.ToRsi(14);
        sut.IsBetween(static x => x.Rsi, 0, 100);
    }

    [TestMethod]
    public void Boundary_WithRandomBars_StaysWithinBounds()
    {
        IReadOnlyList<RsiResult> sut = Data
            .GetRandom(2500)
            .ToRsi(14);

        sut.IsBetween(static x => x.Rsi, 0d, 100d);
    }

    [TestMethod]
    public void SmallLookback_WithOnePeriod_ReturnsExpectedResult()
    {
        const int lookbackPeriods = 1;
        IReadOnlyList<RsiResult> sut = Bars
            .ToRsi(lookbackPeriods);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Rsi != null).Should().HaveCount(497);

        // four closes repeat the prior close
        Enumerable.Range(1, 501).Where(i => Bars[i].Close == Bars[i - 1].Close)
            .Should().Equal(Enumerable.Range(1, 501).Where(i => sut[i].Rsi == null));

        // sample values
        sut[28].Rsi.Should().Be(100);
        sut[52].Rsi.Should().Be(0);
    }

    [TestMethod]
    public void NoGainOrLoss_IsNull_UntilPricesMove()
    {
        IReadOnlyList<Bar> flat = [.. Bars.Select(static (b, i) => i < 50 ? b with { Close = 100 } : b)];
        IReadOnlyList<Bar> rise = [.. Bars.Select(static (b, i) => b with { Close = 100 + i })];
        IReadOnlyList<Bar> fall = [.. Bars.Select(static (b, i) => b with { Close = 1000 - i })];

        IReadOnlyList<RsiResult> sut = flat.ToRsi(14);

        sut.Take(50).Should().OnlyContain(static x => x.Rsi == null);
        sut.Skip(50).Should().OnlyContain(static x => x.Rsi != null);

        // gains without losses, and losses without gains, are true extremes
        rise.ToRsi(14).Skip(14).Should().OnlyContain(static x => x.Rsi == 100);
        fall.ToRsi(14).Skip(14).Should().OnlyContain(static x => x.Rsi == 0);
    }

    [TestMethod]
    public void NoGainOrLoss_AfterPricesMove_HoldsRsi()
    {
        // one period has no prior average to hold
        ThenFlat(100).ToRsi(1).Skip(61).Take(39).Should().OnlyContain(static x => x.Rsi == null);

        foreach (int lookbackPeriods in (int[])[2, 3, 14])
        {
            // long enough for the averages of the shortest lookback to shrink to 0
            IReadOnlyList<RsiResult> sut = ThenFlat(1500).ToRsi(lookbackPeriods);

            sut[59].Rsi.Should().NotBeNull();
            sut.Skip(60).Take(1440).Should().OnlyContain(x => x.Rsi == sut[59].Rsi);
            sut[1500].Rsi.Should().NotBe(sut[59].Rsi);
        }
    }

    /// <summary>
    /// Bars that move, hold one close from index 59 until <paramref name="flatEnd"/>, then move again.
    /// </summary>
    internal static IReadOnlyList<Bar> ThenFlat(int flatEnd)
        => [.. Enumerable.Range(0, flatEnd + 60).Select(i => {
            decimal close = Bars[i < 60 ? i : i < flatEnd ? 59 : i - flatEnd + 60].Close;
            return new Bar(Bars[0].Timestamp.AddDays(i), close, close, close, close, 1000);
        })];

    [TestMethod]
    public void CryptoData_WithBitcoinBars_ReturnsExpectedCount()
    {
        IReadOnlyList<Bar> btc = Data.GetBitcoin();

        IReadOnlyList<RsiResult> sut = btc
            .ToRsi(1);

        sut.Should().HaveCount(1246);
    }

    [TestMethod]
    public void UseReusable_ClosePrice_ReturnsExpectedResult()
    {
        IReadOnlyList<RsiResult> sut = Bars
            .Use(CandlePart.Close)
            .ToRsi();

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Rsi != null).Should().HaveCount(488);
    }

    [TestMethod]
    public void Chainee_FromSma_ReturnsExpectedResult()
    {
        IReadOnlyList<RsiResult> sut = Bars
            .ToSma(2)
            .ToRsi();

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Rsi != null).Should().HaveCount(487);
    }

    [TestMethod]
    public void ChainFromResults_ToSma_ReturnsExpectedResult()
    {
        IReadOnlyList<SmaResult> sut = Bars
            .ToRsi()
            .ToSma(10);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Sma != null).Should().HaveCount(479);
    }

    [TestMethod]
    public void NaN_WithNanInputs_DoesNotProduceNaN()
    {
        IReadOnlyList<RsiResult> sut = Data.GetBtcUsdNan()
            .ToRsi();

        sut.Where(static x => x.Rsi is double v && double.IsNaN(v)).Should().BeEmpty();
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<RsiResult> sut = BadBars
            .ToRsi(20);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Rsi is double v && double.IsNaN(v)).Should().BeEmpty();
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<RsiResult> r0 = Nobars
            .ToRsi();

        r0.Should().BeEmpty();

        IReadOnlyList<RsiResult> r1 = Onebar
            .ToRsi();

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Removed_WithWarmupPeriods_TruncatesResults()
    {
        IReadOnlyList<RsiResult> sut = Bars
            .ToRsi()
            .RemoveWarmupPeriods();

        // assertions
        sut.Should().HaveCount(502 - (10 * 14));
        sut[^1].Rsi.Should().BeApproximately(42.0773, Money4);
    }

    /// <summary>
    /// bad lookback period
    /// </summary>
    [TestMethod]
    public void Exceptions_InvalidLookback_ThrowsArgumentOutOfRangeException()
        => FluentActions
            .Invoking(static () => Bars.ToRsi(0))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>();
}
