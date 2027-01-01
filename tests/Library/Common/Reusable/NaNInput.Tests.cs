using System.Reflection;

// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Reusables;

/// <summary>
/// Chained input with NaN gaps: every style matches its Series, and no nullable
/// result property carries NaN or Infinity. NaN stands in for null inside calculations, and
/// only the non-nullable <see cref="IReusable.Value"/> shows it, so results can chain.
/// </summary>
[TestClass]
public class NaNInputTests : TestBase
{
    // zeroed bars make ROC(1) emit NaN mid-series: single, consecutive, and late gaps
    private static readonly int[] zeroes = [30, 61, 62, 63, 200];

    // SMA warmup NaNs, plus single, consecutive, and trailing NaNs mid-series
    private static readonly int[] nanGaps = [30, 61, 62, 63, 200, 501];

    private static readonly IReadOnlyList<IReusable> nanValues
        = [.. Bars.ToSma(5).Select(static (x, i) =>
            (IReusable)new TimeValue(x.Timestamp, nanGaps.Contains(i) ? double.NaN : x.Value))];

    private static readonly Dictionary<string, NaNCase> cases = new NaNCase[] {
        NaNCase.Of("ALLIGATOR", static s => s.ToAlligator(), static s => s.ToAlligatorList(), static p => p.ToAlligatorHub()),
        NaNCase.Of("ALMA", static s => s.ToAlma(), static s => s.ToAlmaList(), static p => p.ToAlmaHub()),
        NaNCase.Of("AWESOME", static s => s.ToAwesome(), static s => s.ToAwesomeList(), static p => p.ToAwesomeHub()),
        NaNCase.Of("BB", static s => s.ToBollingerBands(), static s => s.ToBollingerBandsList(), static p => p.ToBollingerBandsHub()),
        NaNCase.Of("CMO", static s => s.ToCmo(14), static s => s.ToCmoList(14), static p => p.ToCmoHub(14)),
        NaNCase.Of("CRSI", static s => s.ToConnorsRsi(), static s => s.ToConnorsRsiList(), static p => p.ToConnorsRsiHub()),
        NaNCase.Of("DEMA", static s => s.ToDema(14), static s => s.ToDemaList(14), static p => p.ToDemaHub(14)),
        NaNCase.Of("DPO", static s => s.ToDpo(14), static s => s.ToDpoList(14), static p => p.ToDpoHub(14)),
        NaNCase.Of("DPO2", static s => s.ToDpo(2), static s => s.ToDpoList(2), static p => p.ToDpoHub(2)),
        NaNCase.Of("DYNAMIC", static s => s.ToDynamic(14), static s => s.ToDynamicList(14), static p => p.ToDynamicHub(14)),
        NaNCase.Of("EMA", static s => s.ToEma(14), static s => s.ToEmaList(14), static p => p.ToEmaHub(14)),
        NaNCase.Of("EPMA", static s => s.ToEpma(), static s => s.ToEpmaList(), static p => p.ToEpmaHub()),
        NaNCase.Of("FISHER", static s => s.ToFisherTransform(), static s => s.ToFisherTransformList(), static p => p.ToFisherTransformHub()),
        NaNCase.Of("GATOR", static s => s.ToGator(), static s => s.ToGatorList(), static p => p.ToGatorHub()),
        NaNCase.Of("HMA", static s => s.ToHma(14), static s => s.ToHmaList(14), static p => p.ToHmaHub(14)),
        NaNCase.Of("HTL", static s => s.ToHtTrendline(), static s => s.ToHtTrendlineList(), static p => p.ToHtTrendlineHub()),
        NaNCase.Of("HURST", static s => s.ToHurst(), static s => s.ToHurstList(), static p => p.ToHurstHub()),
        NaNCase.Of("KAMA", static s => s.ToKama(), static s => s.ToKamaList(), static p => p.ToKamaHub()),
        NaNCase.Of("MACD", static s => s.ToMacd(), static s => s.ToMacdList(), static p => p.ToMacdHub()),
        NaNCase.Of("MAENV", static s => s.ToMaEnvelopes(20), static s => s.ToMaEnvelopesList(20), static p => p.ToMaEnvelopesHub(20)),
        NaNCase.Of("MAMA", static s => s.ToMama(), static s => s.ToMamaList(), static p => p.ToMamaHub()),
        NaNCase.Of("PMO", static s => s.ToPmo(), static s => s.ToPmoList(), static p => p.ToPmoHub()),
        NaNCase.Of("ROC", static s => s.ToRoc(14), static s => s.ToRocList(14), static p => p.ToRocHub(14)),
        NaNCase.Of("ROCWB", static s => s.ToRocWb(), static s => s.ToRocWbList(), static p => p.ToRocWbHub()),
        NaNCase.Of("RSI", static s => s.ToRsi(), static s => s.ToRsiList(), static p => p.ToRsiHub()),
        NaNCase.Of("RSI3", static s => s.ToRsi(3), static s => s.ToRsiList(3), static p => p.ToRsiHub(3)),
        NaNCase.Of("SLOPE", static s => s.ToSlope(14), static s => s.ToSlopeList(14), static p => p.ToSlopeHub(14)),
        NaNCase.Of("SMA", static s => s.ToSma(14), static s => s.ToSmaList(14), static p => p.ToSmaHub(14)),
        NaNCase.Of("SMA-ANALYSIS", static s => s.ToSmaAnalysis(14), static s => s.ToSmaAnalysisList(14), static p => p.ToSmaAnalysisHub(14)),
        NaNCase.Of("SMMA", static s => s.ToSmma(14), static s => s.ToSmmaList(14), static p => p.ToSmmaHub(14)),
        NaNCase.Of("STC", static s => s.ToStc(), static s => s.ToStcList(), static p => p.ToStcHub()),
        NaNCase.Of("STDEV", static s => s.ToStdDev(14), static s => s.ToStdDevList(14), static p => p.ToStdDevHub(14)),
        NaNCase.Of("STOCHRSI", static s => s.ToStochRsi(), static s => s.ToStochRsiList(), static p => p.ToStochRsiHub()),
        NaNCase.Of("T3", static s => s.ToT3(), static s => s.ToT3List(), static p => p.ToT3Hub()),
        NaNCase.Of("TEMA", static s => s.ToTema(), static s => s.ToTemaList(), static p => p.ToTemaHub()),
        NaNCase.Of("TRIX", static s => s.ToTrix(), static s => s.ToTrixList(), static p => p.ToTrixHub()),
        NaNCase.Of("TSI", static s => s.ToTsi(), static s => s.ToTsiList(), static p => p.ToTsiHub()),
        NaNCase.Of("ULCER", static s => s.ToUlcerIndex(), static s => s.ToUlcerIndexList(), static p => p.ToUlcerIndexHub()),
        NaNCase.Of("WMA", static s => s.ToWma(14), static s => s.ToWmaList(14), static p => p.ToWmaHub(14)),
    }.ToDictionary(static c => c.Name);

    public static IEnumerable<object[]> Indicators => cases.Keys.Select(static k => new object[] { k });

    [TestMethod]
    [DynamicData(nameof(Indicators))]
    public void Series_WithNaNValues_HasNoNaNInNullableResults(string indicator)
        => cases[indicator].AssertSeries();

    [TestMethod]
    [DynamicData(nameof(Indicators))]
    public void BufferList_WithNaNValues_MatchesSeriesExactly(string indicator)
        => cases[indicator].AssertBuffer();

    [TestMethod]
    [DynamicData(nameof(Indicators))]
    public void StreamHub_WithNaNValues_MatchesSeriesExactly(string indicator)
        => cases[indicator].AssertHub();

    [TestMethod]
    [DynamicData(nameof(Indicators))]
    public void StreamHub_PrunedJustAfterNaN_CorrectsAndRestoresExactly(string indicator)
    {
        // the gap at 201 sits just before the cache head, then is the oldest step HT Trendline keeps
        foreach (int head in new[] { 203, 251 })
        {
            cases[indicator].AssertPrunedHub(head);
        }
    }

    [TestMethod]
    [DataRow("HTL")]
    [DataRow("KAMA")]
    public void Series_AfterNaNValues_MatchesFreshStart(string indicator)
        => cases[indicator].AssertFreshStart();

    [TestMethod]
    public void ToGator_WithNaNValues_ExpandsOnlyBetweenTwoValues()
    {
        IReadOnlyList<GatorResult> results = nanValues.ToGator();

        for (int i = 1; i < results.Count; i++)
        {
            GatorResult r = results[i];
            GatorResult prior = results[i - 1];

            r.UpperIsExpanding.HasValue.Should().Be(r.Upper.HasValue && prior.Upper.HasValue, "upper at {0}", i);
            r.LowerIsExpanding.HasValue.Should().Be(r.Lower.HasValue && prior.Lower.HasValue, "lower at {0}", i);
        }
    }

    private static List<Bar> ZeroedBars()
        => [.. Bars.Select(static (b, i) => zeroes.Contains(i)
            ? b with { Open = 0, High = 0, Low = 0, Close = 0 }
            : b)];

    private abstract class NaNCase(string name)
    {
        internal string Name { get; } = name;

        internal static NaNCase<TResult> Of<TResult>(
            string name,
            Func<IReadOnlyList<IReusable>, IReadOnlyList<TResult>> series,
            Func<IReadOnlyList<IReusable>, IReadOnlyList<TResult>> buffer,
            Func<IChainProvider<IReusable>, IStreamObservable<TResult>> hub)
            where TResult : ISeries
            => new(name, series, buffer, hub);

        internal abstract void AssertSeries();
        internal abstract void AssertBuffer();
        internal abstract void AssertHub();
        internal abstract void AssertPrunedHub(int head);
        internal abstract void AssertFreshStart();
    }

    private sealed class NaNCase<TResult>(
        string name,
        Func<IReadOnlyList<IReusable>, IReadOnlyList<TResult>> series,
        Func<IReadOnlyList<IReusable>, IReadOnlyList<TResult>> buffer,
        Func<IChainProvider<IReusable>, IStreamObservable<TResult>> hub)
        : NaNCase(name)
        where TResult : ISeries
    {
        private static readonly PropertyInfo[] nullables = [.. typeof(TResult)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static p => p.PropertyType == typeof(double?))];

        internal override void AssertSeries()
        {
            HasOnlyFiniteOrNull(series(nanValues));
            HasOnlyFiniteOrNull(series(ZeroedBars().ToRoc(1)));
        }

        internal override void AssertBuffer()
        {
            IReadOnlyList<TResult> expected = series(nanValues);
            IReadOnlyList<TResult> actual = buffer(nanValues);

            HasOnlyFiniteOrNull(actual);
            actual.IsExactly(expected);

            // pruning keeps enough state to re-seed after a gap
            BufferList<TResult> list = (BufferList<TResult>)buffer([]);
            list.MaxListSize = 100;
            ((IIncrementFromChain)list).Add(nanValues);
            list.IsExactly(expected.TakeLast(100).ToList());

            // and Clear leaves no NaN state behind
            list.Clear();
            list.MaxListSize = Bars.Count;
            ((IIncrementFromChain)list).Add(Bars);
            list.IsExactly(series(Bars));
        }

        internal override void AssertHub()
        {
            List<Bar> bars = ZeroedBars();

            BarHub barHub = new();
            IStreamObservable<TResult> observer = hub(barHub.ToRocHub(1));

            for (int i = 0; i < bars.Count; i++)
            {
                // skip one just after the NaN run, so its late arrival replays the NaNs
                if (i == 66) { continue; }

                barHub.Add(bars[i]);
            }

            barHub.Add(bars[66]);
            HasOnlyFiniteOrNull(observer.Results);
            observer.Results.IsExactly(series(bars.ToRoc(1)));

            barHub.RemoveAt(70);
            bars.RemoveAt(70);
            observer.Results.IsExactly(series(bars.ToRoc(1)));

            // and once every indicator has recovered from the last gap
            barHub.RemoveAt(400);
            bars.RemoveAt(400);
            observer.Results.IsExactly(series(bars.ToRoc(1)));

            // revising the last zeroed bar to its real values clears its NaN
            Bar revised = Bars[200];
            int at = bars.FindIndex(b => b.Timestamp == revised.Timestamp);
            barHub.Add(revised);
            bars[at] = revised;
            observer.Results.IsExactly(series(bars.ToRoc(1)));

            barHub.EndTransmission();
        }

        internal override void AssertPrunedHub(int head)
        {
            const int cacheSize = 150;
            List<Bar> bars = [.. ZeroedBars().Take(head + cacheSize + 50)];

            BarHub barHub = new(cacheSize);
            IStreamObservable<TResult> observer = hub(barHub.ToRocHub(1));
            barHub.Add(bars.Take(head + cacheSize).ToList());

            BarHub restoredHub = new(cacheSize);
            IStreamObservable<TResult> restored = hub(restoredHub.ToRocHub(1));
            restoredHub.RestoreSnapshot(barHub.CaptureSnapshot());

            bars[head] = bars[head] with { High = bars[head].High + 2, Close = bars[head].Close + 1 };
            AssertBoth(head + cacheSize, bars[head]);

            for (int i = head + cacheSize; i < bars.Count; i++)
            {
                AssertBoth(i + 1, bars[i]);
            }

            void AssertBoth(int count, Bar added)
            {
                IReadOnlyList<TResult> expected = series(bars.Take(count).ToList().ToRoc(1))
                    .TakeLast(cacheSize)
                    .ToList();

                barHub.Add(added);
                observer.Results.IsExactly(expected);

                restoredHub.Add(added);
                restored.Results.IsExactly(expected);
            }
        }

        internal override void AssertFreshStart()
        {
            // the SMA warmup, then the gap at 200
            foreach (int start in new[] { 4, 201 })
            {
                IReadOnlyList<IReusable> source = [.. nanValues.Take(501)];

                series(source).Skip(start).ToList()
                    .IsExactly(series([.. source.Skip(start)]));
            }
        }

        private static void HasOnlyFiniteOrNull(IReadOnlyList<TResult> results)
        {
            for (int i = 0; i < results.Count; i++)
            {
                foreach (PropertyInfo p in nullables)
                {
                    double? value = (double?)p.GetValue(results[i]);
                    (value is null || double.IsFinite(value.Value)).Should().BeTrue(
                        "nullable {0}.{1} at index {2} should carry null, not NaN or Infinity",
                        typeof(TResult).Name, p.Name, i);
                }
            }
        }
    }
}
