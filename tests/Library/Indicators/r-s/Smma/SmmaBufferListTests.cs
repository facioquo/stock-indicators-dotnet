namespace BufferLists;

[TestClass]
public class SmmaBufferListTests : BufferListTestBase, ITestChainBufferList
{
    private const int lookbackPeriods = 20;

    private static readonly IReadOnlyList<IReusable> reusables
       = Bars
        .Cast<IReusable>()
        .ToList();

    private static readonly IReadOnlyList<SmmaResult> series
       = Bars.ToSmma(lookbackPeriods);

    [TestMethod]
    public void AddBar_IncrementsResults()
    {
        SmmaList sut = new(lookbackPeriods);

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
        SmmaList sut = Bars.ToSmmaList(lookbackPeriods);

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void BarsCtor_OnInstantiation_IncrementsResults()
    {
        SmmaList sut = new(lookbackPeriods, Bars);

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public override void Clear_WithState_ResetsState()
    {
        List<Bar> subset = Bars.Take(80).ToList();
        IReadOnlyList<SmmaResult> expected = subset.ToSmma(lookbackPeriods);

        SmmaList sut = new(lookbackPeriods, subset);

        sut.Should().HaveCount(subset.Count);
        sut.IsExactly(expected);

        sut.Clear();

        sut.Should().BeEmpty();

        sut.Add(subset);

        sut.Should().HaveCount(expected.Count);
        sut.IsExactly(expected);
    }

    [TestMethod]
    public void AddReusableItem_IncrementsResults()
    {
        SmmaList sut = new(lookbackPeriods);

        foreach (IReusable item in reusables)
        {
            sut.Add(item);
        }

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddReusableItemBatch_IncrementsResults()
    {
        SmmaList sut = new(lookbackPeriods) { reusables };

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddDateAndValue_IncrementsResults()
    {
        SmmaList sut = new(lookbackPeriods);

        foreach (IReusable item in reusables)
        {
            sut.Add(item.Timestamp, item.Value);
        }

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddNaNValues_FromChainedSource_MatchesSeriesExactly()
    {
        SmmaList sut = new(lookbackPeriods);

        foreach (IReusable item in NaNReusables) { sut.Add(item); }

        sut.Should().HaveCount(NaNReusables.Count);
        sut.IsExactly(NaNReusables.ToSmma(lookbackPeriods));
    }

    [TestMethod]
    public void PruneList_WithNaNValues_MatchesSeriesExactly()
    {
        const int maxListSize = 100;

        SmmaList sut = new(lookbackPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(NaNReusables);

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(NaNReusables.ToSmma(lookbackPeriods).TakeLast(maxListSize).ToList());
    }

    [TestMethod]
    public void Clear_AfterNaNValues_RestartsWarmup()
    {
        SmmaList sut = new(lookbackPeriods, [.. NaNReusables.Take(65)]);

        sut.Clear();
        sut.Add(Bars);

        sut.IsExactly(series);
    }

    [TestMethod]
    public override void PruneList_OverMaxListSize_AutoAdjustsListAndBuffers()
    {
        const int maxListSize = 120;

        SmmaList sut = new(lookbackPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(Bars);

        IReadOnlyList<SmmaResult> expected = series
            .Skip(series.Count - maxListSize)
            .ToList();

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(expected);
    }
}
