namespace StaticSeries;

[TestClass]
public class StochSeriesTests : StaticSeriesTestBase
{
    /// <summary>
    /// Slow
    /// </summary>
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        const int lookbackPeriods = 14;
        const int signalPeriods = 3;
        const int smoothPeriods = 3;

        IReadOnlyList<StochResult> sut = Bars
            .ToStoch(lookbackPeriods, signalPeriods, smoothPeriods);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Oscillator != null).Should().HaveCount(487);
        sut.Where(static x => x.Signal != null).Should().HaveCount(485);

        // sample values
        StochResult r15 = sut[15];
        r15.Oscillator.Should().BeApproximately(81.1253, Money4);
        r15.Signal.Should().BeNull();
        r15.PercentJ.Should().BeNull();

        StochResult r17 = sut[17];
        r17.Oscillator.Should().BeApproximately(92.1307, Money4);
        r17.Signal.Should().BeApproximately(88.4995, Money4);
        r17.PercentJ.Should().BeApproximately(99.3929, Money4);

        StochResult r149 = sut[149];
        r149.Oscillator.Should().BeApproximately(81.6870, Money4);
        r149.Signal.Should().BeApproximately(79.7935, Money4);
        r149.PercentJ.Should().BeApproximately(85.4741, Money4);

        StochResult r249 = sut[249];  // also testing aliases here
        r249.K.Should().BeApproximately(83.2020, Money4);
        r249.D.Should().BeApproximately(83.0813, Money4);
        r249.J.Should().BeApproximately(83.4435, Money4);

        StochResult r501 = sut[501];
        r501.Oscillator.Should().BeApproximately(43.1353, Money4);
        r501.Signal.Should().BeApproximately(35.5674, Money4);
        r501.PercentJ.Should().BeApproximately(58.2712, Money4);
    }

    [TestMethod]
    public void Results_AreAlwaysBounded()
    {
        IReadOnlyList<StochResult> sut = Bars.ToStoch(14, 3, 3);
        sut.IsBetween(static x => x.Oscillator, 0, 100);
        sut.IsBetween(static x => x.Signal, 0, 100);
    }

    /// <summary>
    /// with extra parameters
    /// </summary>
    [TestMethod]
    public void Extended_WithExtraParameters_ReturnsExpectedResult()
    {
        IReadOnlyList<StochResult> sut =
            Bars.ToStoch(9, 3, 3, 5, 4, MaType.SMMA);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.K != null).Should().HaveCount(492);
        sut.Where(static x => x.D != null).Should().HaveCount(490);

        // sample values
        StochResult r9 = sut[9];
        r9.K.Should().BeNull();
        r9.D.Should().BeNull();
        r9.J.Should().BeNull();

        StochResult r10 = sut[10];
        r10.K.Should().BeApproximately(64.0484, Money4);
        r10.D.Should().BeNull();
        r10.J.Should().BeNull();

        StochResult r11 = sut[11];
        r11.K.Should().BeApproximately(54.0625, Money4);
        r11.D.Should().BeNull();
        r11.J.Should().BeNull();

        StochResult r12 = sut[12];
        r12.K.Should().BeApproximately(59.7705, Money4);
        r12.D.Should().BeApproximately(59.2938, Money4);
        r12.J.Should().BeApproximately(61.6773, Money4);

        StochResult r17 = sut[17];
        r17.K.Should().BeApproximately(82.2859, Money4);
        r17.D.Should().BeApproximately(74.9526, Money4);
        r17.J.Should().BeApproximately(111.6191, Money4);

        StochResult r149 = sut[149];
        r149.K.Should().BeApproximately(77.1571, Money4);
        r149.D.Should().BeApproximately(72.8206, Money4);
        r149.J.Should().BeApproximately(94.5030, Money4);

        StochResult r249 = sut[249];  // also testing aliases here
        r249.K.Should().BeApproximately(74.3652, Money4);
        r249.D.Should().BeApproximately(75.5660, Money4);
        r249.J.Should().BeApproximately(69.5621, Money4);

        StochResult r501 = sut[501];
        r501.K.Should().BeApproximately(46.9807, Money4);
        r501.D.Should().BeApproximately(32.0413, Money4);
        r501.J.Should().BeApproximately(106.7382, Money4);
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(5)]
    public void SmmaSmoothing_AnyPeriods_MatchesSmmaOfUnsmoothedOscillator(int signalPeriods)
    {
        const int smoothPeriods = 3;

        IReadOnlyList<StochResult> sut = Bars.ToStoch(9, signalPeriods, smoothPeriods, 3, 2, MaType.SMMA);

        IReadOnlyList<SmmaResult> k = Bars.ToStoch(9, 1, 1).ToSmma(smoothPeriods);
        IReadOnlyList<SmmaResult> d = k.ToSmma(signalPeriods);

        for (int i = 0; i < sut.Count; i++)
        {
            sut[i].K.Should().BeApproximately(k[i].Smma, Money12);
            sut[i].D.Should().BeApproximately(d[i].Smma, Money12);
        }
    }

    [TestMethod]
    public void SmmaSmoothing_AfterFlatPrices_StartsAgainFromAverage()
    {
        // a flat window has no oscillator, so smoothing stops and then starts again
        IReadOnlyList<StochResult> sut = FlatBars.ToStoch(9, 3, 3, 3, 2, MaType.SMMA);

        IReadOnlyList<SmmaResult> k = FlatBars.ToStoch(9, 1, 1).ToSmma(3);
        IReadOnlyList<SmmaResult> d = k.ToSmma(3);

        int restart = k.ToList().FindLastIndex(static x => x.Smma is null) + 1;
        restart.Should().BeGreaterThan(300);

        for (int i = restart - 5; i < sut.Count; i++)
        {
            sut[i].K.Should().BeApproximately(k[i].Smma, Money12);
            sut[i].D.Should().BeApproximately(d[i].Smma, Money12);
        }
    }

    [TestMethod]
    public void ChainFromResults_ToSma_ReturnsExpectedResult()
    {
        IReadOnlyList<SmaResult> sut = Bars
            .ToStoch()
            .ToSma(10);

        sut.Should().HaveCount(502);
        sut.Where(static x => x.Sma != null).Should().HaveCount(478);
    }

    [TestMethod]
    public void NoSignal_WithSignalPeriodOne_EqualsOscillator()
    {
        const int lookbackPeriods = 5;
        const int signalPeriods = 1;
        const int smoothPeriods = 3;

        IReadOnlyList<StochResult> sut = Bars
            .ToStoch(lookbackPeriods, signalPeriods, smoothPeriods);

        // signal equals oscillator
        StochResult r1 = sut[487];
        r1.Signal.Should().Be(r1.Oscillator);

        StochResult r2 = sut[501];
        r2.Signal.Should().Be(r2.Oscillator);
    }

    [TestMethod]
    public void Fast_WithSmoothPeriodOne_ReturnsFastStochastic()
    {
        const int lookbackPeriods = 5;
        const int signalPeriods = 10;
        const int smoothPeriods = 1;

        IReadOnlyList<StochResult> sut = Bars
            .ToStoch(lookbackPeriods, signalPeriods, smoothPeriods);

        // sample values
        StochResult r1 = sut[487];
        r1.Oscillator.Should().BeApproximately(25.0353, Money4);
        r1.Signal.Should().BeApproximately(60.5706, Money4);

        StochResult r2 = sut[501];
        r2.Oscillator.Should().BeApproximately(91.6233, Money4);
        r2.Signal.Should().BeApproximately(36.0608, Money4);
    }

    [TestMethod]
    public void FastSmall_WithMinimalLookback_ReturnsExpectedResult()
    {
        const int lookbackPeriods = 1;
        const int signalPeriods = 10;
        const int smoothPeriods = 1;

        IReadOnlyList<StochResult> sut = Bars
            .ToStoch(lookbackPeriods, signalPeriods, smoothPeriods);

        // sample values
        StochResult r1 = sut[70];
        r1.Oscillator.Should().Be(0);

        StochResult r2 = sut[71];
        r2.Oscillator.Should().Be(100);
    }

    [TestMethod]
    [DataRow(MaType.SMA)]
    [DataRow(MaType.SMMA)]
    public void LookbackOfOne_AnyStyle_StartsWhenWindowIsFull(MaType maType)
    {
        bool isSma = maType == MaType.SMA;

        // smoothed %K
        IReadOnlyList<StochResult> slow = Bars.ToStoch(1, 3, 3, 3, 2, maType);

        slow.Take(2).Should().OnlyContain(static x => x.K == null);
        slow.Skip(2).Should().OnlyContain(static x => x.K != null);
        slow.Take(4).Should().OnlyContain(static x => x.D == null);
        slow.Skip(4).Should().OnlyContain(static x => x.D != null);

        slow[2].K.Should().BeApproximately(79.5486, Money4);
        slow[3].K.Should().BeApproximately(isSma ? 79.8526 : 76.6515, Money4);
        slow[4].K.Should().BeApproximately(isSma ? 53.6542 : 53.2515, Money4);
        slow[4].D.Should().BeApproximately(isSma ? 71.0185 : 69.8172, Money4);
        slow[4].J.Should().BeApproximately(isSma ? 18.9257 : 20.1201, Money4);
        slow[501].K.Should().BeApproximately(isSma ? 71.3993 : 63.3164, Money4);
        slow[501].D.Should().BeApproximately(isSma ? 70.7576 : 50.3281, Money4);

        Bars.ToStochList(1, 3, 3, 3, 2, maType).IsExactly(slow);
        Bars.ToBarHub().ToStochHub(1, 3, 3, 3, 2, maType).Results.IsExactly(slow);

        // unsmoothed %K
        IReadOnlyList<StochResult> fast = Bars.ToStoch(1, 3, 1, 3, 2, maType);

        fast.Should().OnlyContain(static x => x.K != null);
        fast.Take(2).Should().OnlyContain(static x => x.D == null);
        fast.Skip(2).Should().OnlyContain(static x => x.D != null);

        fast[0].K.Should().BeApproximately(69.9454, Money4);
        fast[2].D.Should().BeApproximately(79.5486, Money4);
        fast[3].D.Should().BeApproximately(isSma ? 79.8526 : 76.6515, Money4);
        fast[501].D.Should().BeApproximately(isSma ? 71.3993 : 63.3164, Money4);

        Bars.ToStochList(1, 3, 1, 3, 2, maType).IsExactly(fast);
        Bars.ToBarHub().ToStochHub(1, 3, 1, 3, 2, maType).Results.IsExactly(fast);
    }

    [TestMethod]
    public void NoPriceRange_IsNull_UntilPricesMove()
    {
        IReadOnlyList<Bar> bars = [.. Bars.Select(static (b, i) => i is >= 100 and < 200
            ? b with { High = 100, Low = 100, Close = 100 } : b)];

        IReadOnlyList<StochResult> sut = bars.ToStoch(14, 3, 3);

        // the first full window without a range ends at 113
        sut.Skip(113).Take(87).Should().OnlyContain(static x => x.Oscillator == null);
        sut.Skip(202).Should().OnlyContain(static x => x.Oscillator != null);
        sut.Skip(204).Should().OnlyContain(static x => x.Signal != null);

        foreach (MaType maType in (MaType[])[MaType.SMA, MaType.SMMA])
        {
            IReadOnlyList<StochResult> expected = bars.ToStoch(14, 3, 3, 3, 2, maType);

            bars.ToStochList(14, 3, 3, 3, 2, maType).IsExactly(expected);
            bars.ToBarHub().ToStochHub(14, 3, 3, 3, 2, maType).Results.IsExactly(expected);
        }
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<StochResult> r = BadBars
            .ToStoch(15);

        r.Should().HaveCount(502);
        r.Where(static x => x.Oscillator is double v && double.IsNaN(v)).Should().BeEmpty();
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<StochResult> r0 = Nobars
            .ToStoch();

        r0.Should().BeEmpty();

        IReadOnlyList<StochResult> r1 = Onebar
            .ToStoch();

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Removed_WithWarmupPeriods_TruncatesResults()
    {
        const int lookbackPeriods = 14;
        const int signalPeriods = 3;
        const int smoothPeriods = 3;

        IReadOnlyList<StochResult> sut = Bars
            .ToStoch(lookbackPeriods, signalPeriods, smoothPeriods)
            .RemoveWarmupPeriods();

        // assertions
        sut.Should().HaveCount(502 - (lookbackPeriods + smoothPeriods - 2));

        StochResult last = sut[^1];
        last.Oscillator.Should().BeApproximately(43.1353, Money4);
        last.Signal.Should().BeApproximately(35.5674, Money4);
        last.PercentJ.Should().BeApproximately(58.2712, Money4);
    }

    [TestMethod]
    public void Boundary_WithRandomBars_StaysWithinBounds()
    {
        const int lookbackPeriods = 14;
        const int signalPeriods = 3;
        const int smoothPeriods = 3;

        IReadOnlyList<StochResult> sut = Data
            .GetRandom(2500)
            .ToStoch(lookbackPeriods, signalPeriods, smoothPeriods);

        // test boundary condition

        sut.IsBetween(static x => x.Oscillator, 0d, 100d);
        sut.IsBetween(static x => x.Signal, 0d, 100d);
    }

    [TestMethod]
    public void Issue1127_BoundaryThreshold_Maintained()
    {
        // initialize
        IReadOnlyList<Bar> bars = Data.BarsFromCsv("_issue1127.williamr.revisit.csv");

        // get indicators (using Fast Stochastic parameters to match Williams %R)
        IReadOnlyList<StochResult> sut = bars
            .ToStoch(14, 1, 1);  // Fast Stochastic matches Williams %R formula

        // analyze boundary
        sut.Should().HaveCountGreaterThan(0);
        sut.IsBetween(static x => x.Oscillator, 0d, 100d);
        sut.IsBetween(static x => x.Signal, 0d, 100d);
    }

    [TestMethod]
    public void SmmaReinitialization_WithNanValues()
    {
        // Test SMMA re-initialization logic when NaN values are encountered
        // This verifies that SMMA correctly initializes with SMA (not just current value)
        // when prevK or prevD becomes NaN during processing

        IReadOnlyList<StochResult> sut = BadBars
            .ToStoch(14, 3, 3, 3, 2, MaType.SMMA);

        // Should produce valid results without NaN propagation
        sut.Should().HaveCount(502);
        sut.Where(static x => x.Oscillator is double v && double.IsNaN(v)).Should().BeEmpty();
        sut.Where(static x => x.Signal is double v && double.IsNaN(v)).Should().BeEmpty();

        // Verify some results are calculated (not all null)
        sut.Where(static x => x.Oscillator != null).Should().NotBeEmpty();
        sut.Where(static x => x.Signal != null).Should().NotBeEmpty();
    }

    [TestMethod]
    public void Overloads_AnyCallForm_MatchesFullForm()
    {
        IReadOnlyList<StochResult> expected = Bars.ToStoch(14, 3, 3, 3, 2, MaType.SMA);

        Func<IReadOnlyList<IBar>, int, int, int, IReadOnlyList<StochResult>> shortForm = Stoch.ToStoch;
        Func<IReadOnlyList<IBar>, int, int, int, double, double, MaType, IReadOnlyList<StochResult>> fullForm = Stoch.ToStoch;

        Bars.ToStoch().IsExactly(expected);
        Bars.ToStoch(14).IsExactly(expected);
        Bars.ToStoch(14, 3).IsExactly(expected);
        Bars.ToStoch(14, 3, 3).IsExactly(expected);
        Bars.ToStoch(14, 3, 3, 3).IsExactly(expected);
        Bars.ToStoch(smoothPeriods: 3, kFactor: 3).IsExactly(expected);
        shortForm(Bars, 14, 3, 3).IsExactly(expected);
        fullForm(Bars, 14, 3, 3, 3, 2, MaType.SMA).IsExactly(expected);
    }

    [TestMethod]
    public void Exceptions_InvalidParameters_ThrowsArgumentOutOfRangeException()
    {
        // bad lookback period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToStoch(0));

        // bad signal period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToStoch(14, 0));

        // bad smoothing period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToStoch(14, 3, 0));

        // bad kFactor
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToStoch(9, 3, 1, 0, 2, MaType.SMA));

        // bad dFactor
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToStoch(9, 3, 1, 3, 0, MaType.SMA));

        // bad MA type
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToStoch(9, 3, 3, 3, 2, MaType.ALMA));
    }
}
