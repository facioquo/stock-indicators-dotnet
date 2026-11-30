namespace BufferLists;

[TestClass]
public class EmaBufferListTests : BufferListTestBase, ITestChainBufferList
{
    private const int lookbackPeriods = 14;

    private static readonly IReadOnlyList<IReusable> reusables
       = Bars.Cast<IReusable>().ToList();

    private static readonly IReadOnlyList<EmaResult> series
       = Bars.ToEma(lookbackPeriods);

    // SMA warmup NaNs, plus single, consecutive, and trailing NaNs mid-series
    private static readonly int[] gaps = [30, 61, 62, 63, 200, 501];

    private static readonly IReadOnlyList<IReusable> nanReusables
        = [.. Bars.ToSma(5).Select(static (x, i) =>
            (IReusable)new TimeValue(x.Timestamp, gaps.Contains(i) ? double.NaN : x.Value))];

    [TestMethod]
    public void AddBar_IncrementsResults()
    {
        EmaList sut = new(lookbackPeriods);

        foreach (Bar q in Bars) { sut.Add(q); }

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddBarsBatch_IncrementsResults()
    {
        EmaList sut = Bars.ToEmaList(lookbackPeriods);

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void BarsCtor_OnInstantiation_IncrementsResults()
    {
        EmaList sut = new(lookbackPeriods, Bars);

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddReusableItem_IncrementsResults()
    {
        EmaList sut = new(lookbackPeriods);

        foreach (IReusable item in reusables) { sut.Add(item); }

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddReusableItemBatch_IncrementsResults()
    {
        EmaList sut = new(lookbackPeriods) { reusables };

        sut.Should().HaveCount(Bars.Count);
        sut.IsExactly(series);
    }

    [TestMethod]
    public void AddDateAndValue_IncrementsResults()
    {
        EmaList sut = new(lookbackPeriods);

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
        EmaList sut = new(lookbackPeriods);

        foreach (IReusable item in nanReusables) { sut.Add(item); }

        sut.Should().HaveCount(nanReusables.Count);
        sut.IsExactly(nanReusables.ToEma(lookbackPeriods));
    }

    [TestMethod]
    public void PruneList_WithNaNValues_MatchesSeriesExactly()
    {
        const int maxListSize = 100;

        EmaList sut = new(lookbackPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(nanReusables);

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(nanReusables.ToEma(lookbackPeriods).TakeLast(maxListSize).ToList());
    }

    [TestMethod]
    public void Clear_AfterNaNValues_RestartsWarmup()
    {
        EmaList sut = new(lookbackPeriods, [.. nanReusables.Take(65)]);

        sut.Clear();
        sut.Add(Bars);

        sut.IsExactly(series);
    }

    [TestMethod]
    public override void PruneList_OverMaxListSize_AutoAdjustsListAndBuffers()
    {
        const int maxListSize = 120;

        EmaList sut = new(lookbackPeriods) {
            MaxListSize = maxListSize
        };

        sut.Add(Bars);

        IReadOnlyList<EmaResult> expected
            = series.Skip(series.Count - maxListSize).ToList();

        sut.Should().HaveCount(maxListSize);
        sut.IsExactly(expected);
    }

    [TestMethod]
    public override void Clear_WithState_ResetsState()
    {
        List<Bar> subset = Bars.Take(80).ToList();
        IReadOnlyList<EmaResult> expected = subset.ToEma(lookbackPeriods);

        EmaList sut = new(lookbackPeriods, subset);

        sut.Should().HaveCount(subset.Count);
        sut.IsExactly(expected);

        sut.Clear();

        sut.Should().BeEmpty();

        sut.Add(subset);

        sut.Should().HaveCount(expected.Count);
        sut.IsExactly(expected);
    }
}
