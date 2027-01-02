namespace StaticSeries;

[TestClass]
public class CorrelationSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        IReadOnlyList<CorrResult> sut = Bars
            .ToCorrelation(OtherBars, 20);

        // proper quantities
        // should always be the same number of sut as there is bars
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Correlation != null).Should().HaveCount(483);

        // sample values
        CorrResult r18 = sut[18];
        r18.Correlation.Should().BeNull();
        r18.RSquared.Should().BeNull();

        CorrResult r19 = sut[19];
        r19.Correlation.Should().BeApproximately(0.6933, Money4);
        r19.RSquared.Should().BeApproximately(0.4806, Money4);

        CorrResult r257 = sut[257];
        r257.Correlation.Should().BeApproximately(-0.1347, Money4);
        r257.RSquared.Should().BeApproximately(0.0181, Money4);

        CorrResult r501 = sut[501];
        r501.Correlation.Should().BeApproximately(0.8460, Money4);
        r501.RSquared.Should().BeApproximately(0.7157, Money4);
    }

    [TestMethod]
    public void SwappingHistories_ReturnsSameResults()
    {
        const int lookbackPeriods = 20;

        IReadOnlyList<CorrResult> sutA = Bars
            .ToCorrelation(OtherBars, lookbackPeriods);

        IReadOnlyList<CorrResult> sutB = OtherBars
            .ToCorrelation(Bars, lookbackPeriods);

        sutA.Should().HaveCount(502);
        sutB.Should().HaveCount(502);

        sutA.Should().BeEquivalentTo(
            expectation: sutB,
            config: static options => options
                .WithStrictOrdering()
                .ComparingByMembers<CorrResult>()
                .Excluding(static r => r.VarianceA)
                .Excluding(static r => r.VarianceB),
            because: "Correlation is bi-directional");

        sutA.Select(static a => a.VarianceA).Should().BeEquivalentTo(
            expectation: sutB.Select(static b => b.VarianceB),
            config: static options => options
                .WithStrictOrdering(),
            because: "Variance vectors must map inversely");

        sutB.Select(static b => b.VarianceA).Should().BeEquivalentTo(
            expectation: sutA.Select(static a => a.VarianceB),
            config: static options => options
                .WithStrictOrdering(),
            because: "Variance vectors must map inversely");
    }

    [TestMethod]
    public void Results_AreAlwaysBounded()
    {
        IReadOnlyList<CorrResult> sut = Bars.ToCorrelation(OtherBars, 20);
        sut.IsBetween(static x => x.Correlation, -1, 1);
        sut.IsBetween(static x => x.RSquared, 0, 1);
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(-3)]
    public void LinearSeries_AreAlwaysBounded(double slope)
    {
        List<TimeValue> line = [.. Bars.Select(b => new TimeValue(b.Timestamp, ((double)b.Close * slope) + 7))];
        IReadOnlyList<CorrResult> sut = Bars.ToCorrelation(line, 20);

        sut.IsBetween(static x => x.Correlation, -1, 1);
        sut.IsBetween(static x => x.RSquared, 0, 1);
        sut[^1].RSquared.Should().BeApproximately(1, 1e-14);
    }

    [TestMethod]
    public void UseReusable_ClosePrice_ReturnsExpectedResult()
    {
        IReadOnlyList<CorrResult> sut = Bars
            .Use(CandlePart.Close)
            .ToCorrelation(OtherBars.Use(CandlePart.Close), 20);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Correlation != null).Should().HaveCount(483);
    }

    [TestMethod]
    public void ChainFromResults_ToSma_ReturnsExpectedResult()
    {
        IReadOnlyList<SmaResult> sut = Bars
            .ToCorrelation(OtherBars, 20)
            .ToSma(10);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Sma != null).Should().HaveCount(474);
    }

    [TestMethod]
    public void Chainee_FromSma_ReturnsExpectedResult()
    {
        IReadOnlyList<CorrResult> sut = Bars
            .ToSma(2)
            .ToCorrelation(OtherBars.ToSma(2), 20);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Correlation != null).Should().HaveCount(482);
        sut.Where(static x => x.Correlation is double v && double.IsNaN(v)).Should().BeEmpty();
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<CorrResult> r = BadBars
            .ToCorrelation(BadBars, 15);

        r.Should().HaveCount(502);
        r.Where(static x => x.Correlation is double v && double.IsNaN(v)).Should().BeEmpty();
    }

    [TestMethod]
    public void BigBarValues_DoesNotFail()
    {
        IReadOnlyList<CorrResult> r = BigBars
            .ToCorrelation(BigBars, 150);

        r.Should().HaveCount(1246);
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<CorrResult> r0 = Nobars
            .ToCorrelation(Nobars, 10);

        r0.Should().BeEmpty();

        IReadOnlyList<CorrResult> r1 = Onebar
            .ToCorrelation(Onebar, 10);

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Removed_WithWarmupPeriods_TruncatesResults()
    {
        IReadOnlyList<CorrResult> sut = Bars
            .ToCorrelation(OtherBars, 20)
            .RemoveWarmupPeriods();

        // assertions
        sut.Should().HaveCount(502 - 19);

        CorrResult last = sut[^1];
        last.Correlation.Should().BeApproximately(0.8460, Money4);
        last.RSquared.Should().BeApproximately(0.7157, Money4);
    }

    [TestMethod]
    [DataRow(231.375)]
    [DataRow(2_000d)]
    [DataRow(100_000d)]
    [DataRow(10_000_000d)]
    public void SmallMove_AtAnyPrice_MatchesSameMoveFromZero(double price)
    {
        DateTime start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        List<TimeValue> rising = [.. Enumerable.Range(0, 20).Select(i => new TimeValue(start.AddDays(i), 100 + i))];

        // 1/64 is exact in binary, so both levels hold the same move
        List<TimeValue> AtPrice(double level) => [.. Enumerable.Range(0, 20)
            .Select(i => new TimeValue(start.AddDays(i), i == 7 ? level + 0.015625 : level))];

        CorrResult expected = AtPrice(0).ToCorrelation(rising, 20)[^1];
        CorrResult sut = AtPrice(price).ToCorrelation(rising, 20)[^1];

        sut.VarianceA.Should().BeApproximately(0.0475 * 0.015625 * 0.015625, 1e-17);
        sut.Covariance.Should().BeApproximately(expected.Covariance, 1e-15);
        sut.Correlation.Should().BeApproximately(expected.Correlation, 1e-12);
    }

    [TestMethod]
    public void FlatSeries_WithNaNInOther_HasNoCovariance()
    {
        // the second moving average is still NaN while the price holds
        IReadOnlyList<CorrResult> sut = FlatBars.ToCorrelation(FlatBars.ToSma(200), 20);

        sut[199].VarianceA.Should().Be(0);
        sut[199].Covariance.Should().BeNull();
        sut[218].Covariance.Should().Be(0);
    }

    [TestMethod]
    public void Exceptions_InvalidParameters_ThrowsExpectedException()
    {
        // bad lookback period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => Bars.ToCorrelation(OtherBars, 0));

        // bad eval bars
        IReadOnlyList<Bar> eval = Data.GetCompare(300);
        Assert.ThrowsExactly<InvalidBarsException>(
            () => Bars.ToCorrelation(eval, 30));

        // mismatched bars
        Assert.ThrowsExactly<InvalidBarsException>(
            () => MismatchBars.ToCorrelation(OtherBars, 20));
    }
}
