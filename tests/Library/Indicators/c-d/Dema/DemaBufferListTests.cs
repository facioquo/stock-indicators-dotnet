namespace BufferLists;

[TestClass]
public class DemaBufferListTests : BufferListTestBase, ITestChainBufferList
{
    private const int lookbackPeriods = 14;

    private static readonly IReadOnlyList<IReusable> reusables
       = Bars
        .Cast<IReusable>()
        .ToList();

    private static readonly IReadOnlyList<DemaResult> series
       = Bars.ToDema(lookbackPeriods);

    [TestMethod]
    public void AddBar_IncrementsResults()
    {
        DemaList sut = new(lookbackPeriods);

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
        DemaList sut = Bars.ToDemaList(lookbackPeriods);

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void BarsCtor_OnInstantiation_IncrementsResults()
    {
        DemaList sut = new(lookbackPeriods, Bars);

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddReusableItem_IncrementsResults()
    {
        DemaList sut = new(lookbackPeriods);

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
        DemaList sut = new(lookbackPeriods) { reusables };

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddDateAndValue_IncrementsResults()
    {
        DemaList sut = new(lookbackPeriods);

        foreach (IReusable item in reusables)
        {
            sut.Add(item.Timestamp, item.Value);
        }

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public override void Clear_WithState_ResetsState()
    {
        List<Bar> subset = Bars.Take(80).ToList();
        IReadOnlyList<DemaResult> expected = subset.ToDema(lookbackPeriods);

        DemaList sut = new(lookbackPeriods, subset);

        sut.Should().HaveCount(subset.Count);
        sut.IsExactly(expected);

        sut.Clear();

        sut.Should().BeEmpty();

        sut.Add(subset);

        sut.Should().HaveCount(expected.Count);
        sut.IsExactly(expected);
    }

    [TestMethod]
    public void AddNaNValues_FromChainedSource_MatchesSeriesExactly()
    {
        DemaList sut = new(lookbackPeriods);

        foreach (IReusable item in NaNReusables) { sut.Add(item); }

        sut.Should().HaveCount(NaNReusables.Count);
        sut.IsExactly(NaNReusables.ToDema(lookbackPeriods));
    }

    [TestMethod]
    public void PruneList_WithNaNValues_MatchesSeriesExactly()
    {
        const int maxListSize = 100;

        DemaList sut = new(lookbackPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(NaNReusables);

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(NaNReusables.ToDema(lookbackPeriods).TakeLast(maxListSize).ToList());
    }

    [TestMethod]
    public void Clear_AfterNaNValues_RestartsWarmup()
    {
        DemaList sut = new(lookbackPeriods, [.. NaNReusables.Take(65)]);

        sut.Clear();
        sut.Add(Bars);

        sut.IsExactly(series);
    }

    [TestMethod]
    public override void PruneList_OverMaxListSize_AutoAdjustsListAndBuffers()
    {
        const int maxListSize = 120;

        DemaList sut = new(lookbackPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(Bars);

        IReadOnlyList<DemaResult> expected = series
            .Skip(series.Count - maxListSize)
            .ToList();

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(expected);
    }
}
