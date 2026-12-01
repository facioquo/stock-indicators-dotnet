using System.Reflection;

namespace Reusables;

/// <summary>
/// Chained input with NaN gaps: every style matches its Series, and no nullable
/// result property carries NaN. NaN stands in for null inside calculations, and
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
        NaNCase.Of("ALLIGATOR", s => s.ToAlligator(), s => s.ToAlligatorList(), p => p.ToAlligatorHub()),
        NaNCase.Of("ALMA", s => s.ToAlma(), s => s.ToAlmaList(), p => p.ToAlmaHub()),
        NaNCase.Of("AWESOME", s => s.ToAwesome(), s => s.ToAwesomeList(), p => p.ToAwesomeHub()),
        NaNCase.Of("BB", s => s.ToBollingerBands(), s => s.ToBollingerBandsList(), p => p.ToBollingerBandsHub()),
        NaNCase.Of("CMO", s => s.ToCmo(14), s => s.ToCmoList(14), p => p.ToCmoHub(14)),
        NaNCase.Of("CRSI", s => s.ToConnorsRsi(), s => s.ToConnorsRsiList(), p => p.ToConnorsRsiHub()),
        NaNCase.Of("DEMA", s => s.ToDema(14), s => s.ToDemaList(14), p => p.ToDemaHub(14)),
        NaNCase.Of("DPO", s => s.ToDpo(14), s => s.ToDpoList(14), p => p.ToDpoHub(14)),
        NaNCase.Of("DPO2", s => s.ToDpo(2), s => s.ToDpoList(2), p => p.ToDpoHub(2)),
        NaNCase.Of("DYNAMIC", s => s.ToDynamic(14), s => s.ToDynamicList(14), p => p.ToDynamicHub(14)),
        NaNCase.Of("EMA", s => s.ToEma(14), s => s.ToEmaList(14), p => p.ToEmaHub(14)),
        NaNCase.Of("EPMA", s => s.ToEpma(), s => s.ToEpmaList(), p => p.ToEpmaHub()),
        NaNCase.Of("FISHER", s => s.ToFisherTransform(), s => s.ToFisherTransformList(), p => p.ToFisherTransformHub()),
        NaNCase.Of("GATOR", s => s.ToGator(), s => s.ToGatorList(), p => p.ToGatorHub()),
        NaNCase.Of("HMA", s => s.ToHma(14), s => s.ToHmaList(14), p => p.ToHmaHub(14)),
        NaNCase.Of("HTL", s => s.ToHtTrendline(), s => s.ToHtTrendlineList(), p => p.ToHtTrendlineHub()),
        NaNCase.Of("HURST", s => s.ToHurst(), s => s.ToHurstList(), p => p.ToHurstHub()),
        NaNCase.Of("KAMA", s => s.ToKama(), s => s.ToKamaList(), p => p.ToKamaHub()),
        NaNCase.Of("MACD", s => s.ToMacd(), s => s.ToMacdList(), p => p.ToMacdHub()),
        NaNCase.Of("MAENV", s => s.ToMaEnvelopes(20), s => s.ToMaEnvelopesList(20), p => p.ToMaEnvelopesHub(20)),
        NaNCase.Of("MAMA", s => s.ToMama(), s => s.ToMamaList(), p => p.ToMamaHub()),
        NaNCase.Of("PMO", s => s.ToPmo(), s => s.ToPmoList(), p => p.ToPmoHub()),
        NaNCase.Of("ROC", s => s.ToRoc(14), s => s.ToRocList(14), p => p.ToRocHub(14)),
        NaNCase.Of("ROCWB", s => s.ToRocWb(), s => s.ToRocWbList(), p => p.ToRocWbHub()),
        NaNCase.Of("RSI", s => s.ToRsi(), s => s.ToRsiList(), p => p.ToRsiHub()),
        NaNCase.Of("RSI3", s => s.ToRsi(3), s => s.ToRsiList(3), p => p.ToRsiHub(3)),
        NaNCase.Of("SLOPE", s => s.ToSlope(14), s => s.ToSlopeList(14), p => p.ToSlopeHub(14)),
        NaNCase.Of("SMA", s => s.ToSma(14), s => s.ToSmaList(14), p => p.ToSmaHub(14)),
        NaNCase.Of("SMA-ANALYSIS", s => s.ToSmaAnalysis(14), s => s.ToSmaAnalysisList(14), p => p.ToSmaAnalysisHub(14)),
        NaNCase.Of("SMMA", s => s.ToSmma(14), s => s.ToSmmaList(14), p => p.ToSmmaHub(14)),
        NaNCase.Of("STC", s => s.ToStc(), s => s.ToStcList(), p => p.ToStcHub()),
        NaNCase.Of("STDEV", s => s.ToStdDev(14), s => s.ToStdDevList(14), p => p.ToStdDevHub(14)),
        NaNCase.Of("STOCHRSI", s => s.ToStochRsi(), s => s.ToStochRsiList(), p => p.ToStochRsiHub()),
        NaNCase.Of("T3", s => s.ToT3(), s => s.ToT3List(), p => p.ToT3Hub()),
        NaNCase.Of("TEMA", s => s.ToTema(), s => s.ToTemaList(), p => p.ToTemaHub()),
        NaNCase.Of("TRIX", s => s.ToTrix(), s => s.ToTrixList(), p => p.ToTrixHub()),
        NaNCase.Of("TSI", s => s.ToTsi(), s => s.ToTsiList(), p => p.ToTsiHub()),
        NaNCase.Of("ULCER", s => s.ToUlcerIndex(), s => s.ToUlcerIndexList(), p => p.ToUlcerIndexHub()),
        NaNCase.Of("WMA", s => s.ToWma(14), s => s.ToWmaList(14), p => p.ToWmaHub(14)),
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
            HasNoNaN(series(nanValues));
            HasNoNaN(series(ZeroedBars().ToRoc(1)));
        }

        internal override void AssertBuffer()
        {
            IReadOnlyList<TResult> expected = series(nanValues);
            IReadOnlyList<TResult> actual = buffer(nanValues);

            HasNoNaN(actual);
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
            HasNoNaN(observer.Results);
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

        private static void HasNoNaN(IReadOnlyList<TResult> results)
        {
            for (int i = 0; i < results.Count; i++)
            {
                foreach (PropertyInfo p in nullables)
                {
                    double? value = (double?)p.GetValue(results[i]);
                    (value is double v && double.IsNaN(v)).Should().BeFalse(
                        "nullable {0}.{1} at index {2} should carry null, not NaN",
                        typeof(TResult).Name, p.Name, i);
                }
            }
        }
    }
}
