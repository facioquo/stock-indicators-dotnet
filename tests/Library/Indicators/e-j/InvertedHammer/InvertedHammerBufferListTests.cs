namespace BufferLists;

[TestClass]
public class InvertedHammerBufferListTests : BufferListTestBase, ITestBarBufferList
{
    private const double minWickRatio = 2;
    private const double maxOppositeWickPercent = 10;
    private const int trendPeriods = 10;

    private static readonly IReadOnlyList<CandleResult> series
       = Bars.ToInvertedHammer(minWickRatio, maxOppositeWickPercent, trendPeriods);

    [TestMethod]
    public void AddBar_IncrementsResults()
    {
        InvertedHammerList sut = [with(minWickRatio, maxOppositeWickPercent, trendPeriods)];

        foreach (Bar bar in Bars)
        {
            sut.Add(bar);
        }

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddBarsBatch_IncrementsResults()
    {
        InvertedHammerList sut = new(minWickRatio, maxOppositeWickPercent, trendPeriods) { Bars };

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void BarsCtor_OnInstantiation_IncrementsResults()
    {
        InvertedHammerList sut = new(minWickRatio, maxOppositeWickPercent, trendPeriods, Bars);

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public override void Clear_WithState_ResetsState()
    {
        List<Bar> subset = Bars.Take(80).ToList();
        IReadOnlyList<CandleResult> expected = subset.ToInvertedHammer(minWickRatio, maxOppositeWickPercent, trendPeriods);

        InvertedHammerList sut = new(minWickRatio, maxOppositeWickPercent, trendPeriods, subset);

        sut.Should().HaveCount(subset.Count);
        sut.IsExactly(expected);

        sut.Clear();

        sut.Should().BeEmpty();

        sut.Add(subset);

        sut.Should().HaveCount(expected.Count);
        sut.IsExactly(expected);
    }

    [TestMethod]
    public void Clear_ThenShapeBarFirst_ReturnsNone()
    {
        // body low 97 < trend 100 after ten flat bars
        Bar invertedHammer = new(EvalDate.AddDays(10), 97m, 107m, 97m, 98m, 0m);

        InvertedHammerList sut = new(minWickRatio, maxOppositeWickPercent, trendPeriods);

        for (int i = 0; i < 10; i++)
        {
            sut.Add(new Bar(EvalDate.AddDays(i), 100m, 100m, 100m, 100m, 0m));
        }

        sut.Add(invertedHammer);
        sut[10].Match.Should().Be(Match.BullSignal);

        sut.Clear();
        sut.Add(invertedHammer);

        // the first bar has no trend
        sut[0].Match.Should().Be(Match.None);
    }

    [TestMethod]
    public override void PruneList_OverMaxListSize_AutoAdjustsListAndBuffers()
    {
        const int maxListSize = 120;

        InvertedHammerList sut = new(minWickRatio, maxOppositeWickPercent, trendPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(Bars);

        IReadOnlyList<CandleResult> expected = series
            .Skip(series.Count - maxListSize)
            .ToList();

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(expected);
    }
}
