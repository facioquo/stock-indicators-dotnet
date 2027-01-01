namespace Tests.Common;

[TestClass]
public class Chains : TestBase
{
    private static readonly Dictionary<string, Func<IEnumerable<IReusableResult>, IEnumerable<IReusableResult>>> Chained = new() {
        ["ALMA"] = static x => x.GetAlma(10),
        ["Bollinger Bands"] = static x => x.GetBollingerBands(20),
        ["CMO"] = static x => x.GetCmo(14),
        ["ConnorsRSI"] = static x => x.GetConnorsRsi(),
        ["DEMA"] = static x => x.GetDema(20),
        ["Dynamic"] = static x => x.GetDynamic(14),
        ["EMA"] = static x => x.GetEma(20),
        ["EPMA"] = static x => x.GetEpma(20),
        ["Fisher Transform"] = static x => x.GetFisherTransform(10),
        ["HMA"] = static x => x.GetHma(20),
        ["HT Trendline"] = static x => x.GetHtTrendline(),
        ["Hurst"] = static x => x.GetHurst(100),
        ["KAMA"] = static x => x.GetKama(),
        ["MACD"] = static x => x.GetMacd(),
        ["MAMA"] = static x => x.GetMama(),
        ["PMO"] = static x => x.GetPmo(),
        ["ROC"] = static x => x.GetRoc(20),
        ["ROC with bands"] = static x => x.GetRocWb(20, 5, 5),
        ["RSI"] = static x => x.GetRsi(14),
        ["SMA"] = static x => x.GetSma(20),
        ["SMMA"] = static x => x.GetSmma(20),
        ["Standard deviation"] = static x => x.GetStdDev(20),
        ["STC"] = static x => x.GetStc(),
        ["StochRSI"] = static x => x.GetStochRsi(14, 14, 3, 1),
        ["T3"] = static x => x.GetT3(),
        ["TEMA"] = static x => x.GetTema(20),
        ["TRIX"] = static x => x.GetTrix(14),
        ["TSI"] = static x => x.GetTsi(),
        ["Ulcer index"] = static x => x.GetUlcerIndex(14),
        ["WMA"] = static x => x.GetWma(20)
    };

    private static IEnumerable<object[]> Names => Chained.Keys.Select(static x => new object[] { x });

    [TestMethod]
    [DynamicData(nameof(Names))]
    public void ResumesAfterGap(string name)
    {
        List<IReusableResult> results = Chained[name](TestData.GetGap(200, 2)).ToList();

        Assert.HasCount(502, results, name);
        Assert.IsNotNull(results[199].Value, name);
        Assert.IsNull(results[200].Value, name);
        Assert.IsNotNull(results[^1].Value, name);
        Assert.IsEmpty(results.Where(static x => x.Value is double.NaN), name);
    }

    [TestMethod]
    [DynamicData(nameof(Names))]
    public void AcceptsAllNulls(string name)
    {
        List<IReusableResult> results = Chained[name](TestData.GetGap(0, 502)).ToList();

        Assert.HasCount(502, results, name);
        Assert.IsEmpty(results.Where(static x => x.Value is not null), name);
    }

    [TestMethod]
    public void GatorAndAlligatorResumeAfterGap()
    {
        List<AlligatorResult> alligator = TestData.GetGap(200, 2).GetAlligator().ToList();
        List<GatorResult> gator = TestData.GetGap(200, 2).GetGator().ToList();

        Assert.IsNull(alligator[208].Jaw);
        Assert.IsNotNull(alligator[^1].Jaw);
        Assert.IsNotNull(alligator[^1].Teeth);
        Assert.IsNotNull(alligator[^1].Lips);
        Assert.IsNotNull(gator[^1].Upper);
        Assert.IsNotNull(gator[^1].Lower);

        // direction needs both the current and prior values
        Assert.IsNull(gator[205].Lower);
        Assert.IsEmpty(gator.Where(static x => x.Upper is null && x.UpperIsExpanding is not null));
        Assert.IsEmpty(gator.Where(static x => x.Lower is null && x.LowerIsExpanding is not null));
    }

    [TestMethod]
    [DataRow("HT Trendline")]
    [DataRow("KAMA")]
    public void RestartsFreshAfterGap(string name)
    {
        List<SmaResult> source = TestData.GetGap(200, 2);

        List<double?> resumed = Chained[name](source).Skip(202).Select(static x => x.Value).ToList();
        List<double?> fresh = Chained[name](source.Skip(202).ToList()).Select(static x => x.Value).ToList();

        Assert.HasCount(300, resumed);
        Assert.AreSequenceEqual(fresh, resumed);
    }
}
