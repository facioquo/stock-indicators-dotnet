namespace StaticSeries;

[TestClass]
public class IchimokuSeriesTests : StaticSeriesTestBase
{
    [TestMethod]
    public override void DefaultParameters_ReturnsExpectedResults()
    {
        const int tenkanPeriods = 9;
        const int kijunPeriods = 26;
        const int senkouBPeriods = 52;

        IReadOnlyList<IchimokuResult> sut = Bars
            .ToIchimoku(tenkanPeriods, kijunPeriods, senkouBPeriods);

        // proper quantities
        sut.Should().HaveCount(502);
        sut.Where(static x => x.TenkanSen != null).Should().HaveCount(494);
        sut.Where(static x => x.KijunSen != null).Should().HaveCount(477);
        sut.Where(static x => x.SenkouSpanA != null).Should().HaveCount(451);
        sut.Where(static x => x.SenkouSpanB != null).Should().HaveCount(425);
        sut.Where(static x => x.ChikouSpan != null).Should().HaveCount(476);

        // sample values
        IchimokuResult r1 = sut[51];
        r1.TenkanSen.Should().Be(224.465);
        r1.KijunSen.Should().Be(221.94);
        r1.SenkouSpanA.Should().Be(214.83249999999998);
        r1.SenkouSpanB.Should().BeNull();
        r1.ChikouSpan.Should().Be(226.35);

        IchimokuResult r2 = sut[249];
        r2.TenkanSen.Should().Be(257.15);
        r2.KijunSen.Should().Be(253.08499999999998);
        r2.SenkouSpanA.Should().Be(246.3125);
        r2.SenkouSpanB.Should().Be(241.685);
        r2.ChikouSpan.Should().Be(259.21);

        IchimokuResult r3 = sut[475];
        r3.TenkanSen.Should().Be(265.575);
        r3.KijunSen.Should().Be(263.965);
        r3.SenkouSpanA.Should().Be(274.9475);
        r3.SenkouSpanB.Should().Be(274.95000000000005);
        r3.ChikouSpan.Should().Be(245.28);

        IchimokuResult r4 = sut[501];
        r4.TenkanSen.Should().Be(241.26);
        r4.KijunSen.Should().Be(251.505);
        r4.SenkouSpanA.Should().Be(264.77);
        r4.SenkouSpanB.Should().Be(269.82);
        r4.ChikouSpan.Should().BeNull();
    }

    [TestMethod]
    public void CustomSenkouOffset_LargeOffset_StartsSpanAAtExpectedIndex()
    {
        (int offset, int expectedStart)[] cases =
        [
            (27, 52),
            (52, 77),
            (100, 125)
        ];

        foreach ((int senkouOffset, int expectedStart) in cases)
        {
            IReadOnlyList<IchimokuResult> sut = Bars
                .ToIchimoku(9, 26, 52, senkouOffset, senkouOffset);

            sut.ToList().FindIndex(static x => x.SenkouSpanA is not null).Should().Be(expectedStart);
        }
    }

    [TestMethod]
    public void Extended_WithMoreBars_ReturnsExpectedResult()
    {
        IReadOnlyList<IchimokuResult> sut = Bars
            .ToIchimoku(3, 13, 40, 0, 0);

        sut.Should().HaveCount(502);
    }

    [TestMethod]
    public override void BadBars_DoesNotFail()
    {
        IReadOnlyList<IchimokuResult> r = BadBars
            .ToIchimoku();

        r.Should().HaveCount(502);
    }

    [TestMethod]
    public override void NoBars_ReturnsEmpty()
    {
        IReadOnlyList<IchimokuResult> r0 = Nobars
            .ToIchimoku();

        r0.Should().BeEmpty();

        IReadOnlyList<IchimokuResult> r1 = Onebar
            .ToIchimoku();

        r1.Should().HaveCount(1);
    }

    [TestMethod]
    public void Condense_WithNoThreshold_RemovesNullValues()
    {
        IReadOnlyList<IchimokuResult> sut = Bars
            .ToIchimoku()
            .Condense();

        sut.Should().HaveCount(502);
    }

    [TestMethod]
    public void Exceptions_InvalidLookback_ThrowsArgumentOutOfRangeException()
    {
        // bad signal period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimoku(0));

        // bad short span period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimoku(9, 0));

        // bad long span period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimoku(9, 26, 26));

        // invalid offsets
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimoku(9, 26, 52, -1));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimoku(9, 26, 52, -1, 12));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimoku(9, 26, 52, 12, -1));
    }

    [TestMethod]
    public void Forward_DefaultParameters_ReturnsProjectedCloud()
    {
        TimeSpan interval = TimeSpan.FromDays(1);

        IReadOnlyList<IchimokuResult> sut = Bars
            .ToIchimokuForward(interval);

        // one result per forward period
        sut.Should().HaveCount(26);
        sut.Should().AllSatisfy(static x => {
            x.TenkanSen.Should().BeNull();
            x.KijunSen.Should().BeNull();
            x.ChikouSpan.Should().BeNull();
            x.SenkouSpanA.Should().NotBeNull();
            x.SenkouSpanB.Should().NotBeNull();
        });

        // extrapolated timestamps
        DateTime last = Bars[^1].Timestamp;
        sut[0].Timestamp.Should().Be(last + interval);
        sut[25].Timestamp.Should().Be(last + (26 * interval));

        // first forward value is projected from the bar 25 before the last bar
        IReadOnlyList<IchimokuResult> series = Bars.ToIchimoku();
        IchimokuResult s = series[501 - 25];
        sut[0].SenkouSpanA.Should().Be((s.TenkanSen + s.KijunSen) / 2);
    }

    [TestMethod]
    public void Forward_ShorterOverload_UsesKijunPeriodsAsOffset()
    {
        const int kijunPeriods = 13;

        IReadOnlyList<IchimokuResult> sut = Bars
            .ToIchimokuForward(TimeSpan.FromDays(1), 9, kijunPeriods, 52);

        IReadOnlyList<IchimokuResult> expected = Bars
            .ToIchimokuForward(TimeSpan.FromDays(1), 9, kijunPeriods, 52, kijunPeriods);

        sut.Should().HaveCount(kijunPeriods);
        sut.IsExactly(expected);
    }

    [TestMethod]
    public void Forward_MatchesSeriesOnLaterBars()
    {
        // forward values from a truncated history must equal the
        // Series Senkou values once those later bars exist
        const int offset = 26;
        int cut = Bars.Count - offset;
        IReadOnlyList<IBar> truncated = Bars.Take(cut).ToList();

        IReadOnlyList<IchimokuResult> sut = truncated
            .ToIchimokuForward(TimeSpan.FromDays(1), 9, 26, 52, offset);

        IReadOnlyList<IchimokuResult> series = Bars
            .ToIchimoku(9, 26, 52, offset);

        sut.Should().HaveCount(offset);

        for (int j = 0; j < offset; j++)
        {
            sut[j].SenkouSpanA.Should().Be(series[cut + j].SenkouSpanA);
            sut[j].SenkouSpanB.Should().Be(series[cut + j].SenkouSpanB);
        }
    }

    [TestMethod]
    public void Forward_LargeOffset_MatchesSeriesOnLaterBars()
    {
        // forward values from a truncated history must equal the
        // Series Senkou values once those later bars exist
        (int offset, int expectedStart)[] cases =
        [
            (27, 52),
            (52, 77),
            (100, 125)
        ];

        foreach ((int offset, int expectedStart) in cases)
        {
            int cut = Bars.Count - offset;
            IReadOnlyList<IBar> truncated = Bars.Take(cut).ToList();

            IReadOnlyList<IchimokuResult> sut = truncated
                .ToIchimokuForward(TimeSpan.FromDays(1), 9, 26, 52, offset);

            IReadOnlyList<IchimokuResult> series = Bars
                .ToIchimoku(9, 26, 52, offset);

            sut.Should().HaveCount(offset);

            for (int j = 0; j < offset; j++)
            {
                sut[j].SenkouSpanA.Should().Be(series[cut + j].SenkouSpanA);
                sut[j].SenkouSpanB.Should().Be(series[cut + j].SenkouSpanB);
            }

            // a history that ends one bar before the first Span A bar puts the
            // first forward value on the #2647 warmup boundary
            IReadOnlyList<IBar> warmupHistory = Bars.Take(expectedStart).ToList();

            IReadOnlyList<IchimokuResult> warmupForward = warmupHistory
                .ToIchimokuForward(TimeSpan.FromDays(1), 9, 26, 52, offset);

            warmupForward.Should().HaveCount(offset);
            warmupForward[0].SenkouSpanA.Should().NotBeNull();

            for (int j = 0; j < offset; j++)
            {
                warmupForward[j].SenkouSpanA.Should().Be(series[expectedStart + j].SenkouSpanA);
                warmupForward[j].SenkouSpanB.Should().Be(series[expectedStart + j].SenkouSpanB);
            }
        }
    }

    [TestMethod]
    public void Forward_InsufficientOrNoBars_ReturnsNullsOrEmpty()
    {
        Nobars.ToIchimokuForward(TimeSpan.FromDays(1))
            .Should().BeEmpty();

        IReadOnlyList<IchimokuResult> r1 = Onebar
            .ToIchimokuForward(TimeSpan.FromDays(1));

        r1.Should().HaveCount(26);
        r1.Should().AllSatisfy(static x => {
            x.SenkouSpanA.Should().BeNull();
            x.SenkouSpanB.Should().BeNull();
        });

        Bars.ToIchimokuForward(TimeSpan.FromDays(1), 9, 26, 52, 0)
            .Should().BeEmpty();
    }

    [TestMethod]
    public void Forward_InvalidArguments_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimokuForward(TimeSpan.Zero));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimokuForward(TimeSpan.FromDays(1), 0));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => Bars.ToIchimokuForward(TimeSpan.FromDays(1), 9, 26, 52, -1));
    }
}
