namespace BufferLists;

[TestClass]
public class TrixBufferListTests : BufferListTestBase, ITestChainBufferList
{
    private const int lookbackPeriods = 14;

    private static readonly IReadOnlyList<IReusable> reusables
       = Bars
        .Cast<IReusable>()
        .ToList();

    private static readonly IReadOnlyList<TrixResult> series
       = Bars.ToTrix(lookbackPeriods);

    [TestMethod]
    public void AddBar_IncrementsResults()
    {
        TrixList sut = new(lookbackPeriods);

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
        TrixList sut = new(lookbackPeriods) { Bars };

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void BarsCtor_OnInstantiation_IncrementsResults()
    {
        TrixList sut = new(lookbackPeriods, Bars);

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public override void Clear_WithState_ResetsState()
    {
        List<Bar> subset = Bars.Take(80).ToList();
        IReadOnlyList<TrixResult> expected = subset.ToTrix(lookbackPeriods);

        TrixList sut = new(lookbackPeriods, subset);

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
        TrixList sut = new(lookbackPeriods);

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
        TrixList sut = new(lookbackPeriods) { reusables };

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddDateAndValue_IncrementsResults()
    {
        TrixList sut = new(lookbackPeriods);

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
        TrixList sut = new(lookbackPeriods);

        foreach (IReusable item in NaNReusables) { sut.Add(item); }

        sut.Should().HaveCount(NaNReusables.Count);
        sut.IsExactly(NaNReusables.ToTrix(lookbackPeriods));
    }

    [TestMethod]
    public void PruneList_WithNaNValues_MatchesSeriesExactly()
    {
        const int maxListSize = 100;

        TrixList sut = new(lookbackPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(NaNReusables);

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(NaNReusables.ToTrix(lookbackPeriods).TakeLast(maxListSize).ToList());
    }

    [TestMethod]
    public void Clear_AfterNaNValues_RestartsWarmup()
    {
        TrixList sut = new(lookbackPeriods, [.. NaNReusables.Take(65)]);

        sut.Clear();
        sut.Add(Bars);

        sut.IsExactly(series);
    }

    [TestMethod]
    public override void PruneList_OverMaxListSize_AutoAdjustsListAndBuffers()
    {
        const int maxListSize = 120;

        TrixList sut = new(lookbackPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(Bars);

        IReadOnlyList<TrixResult> expected = series
            .Skip(series.Count - maxListSize)
            .ToList();

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(expected);
    }
}
