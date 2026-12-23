namespace Performance;

// STREAM-STYLE INDICATORS, PRUNED CACHE

[ShortRunJob, WarmupCount(5), IterationCount(5)]
public class StreamPrunedIndicators
{
    private static readonly IReadOnlyList<Bar> q = Data.GetDefault();
    private static readonly IReadOnlyList<Bar> o = Data.GetCompare();
    private const int n = 14;

    /// <summary>
    /// Cache cap below the bar count, so every bar past it prunes the provider and the hub.
    /// </summary>
    private const int MaxCacheSize = 200;

    /* Unlike StreamIndicators, each operation streams every bar into a new capped
     * provider, so it measures the per-bar cost of adding and pruning, and its
     * allocations include what the hub keeps across prunes. */

    private static object Stream(Func<BarHub, BarHub, object> subscribe)
    {
        BarHub barHub = new(MaxCacheSize);
        BarHub barHubOther = new(MaxCacheSize); // for correlation, beta, etc.
        object hub = subscribe(barHub, barHubOther);

        for (int i = 0; i < q.Count; i++)
        {
            barHubOther.Add(o[i]);
            barHub.Add(q[i]);
        }

        return hub;
    }

    // BENCHMARKS

    /* Parameter arguments should match the Perf.Stream.cs equivalents */

    [Benchmark] public object AdlHub() => Stream(static (barHub, _) => barHub.ToAdlHub());
    [Benchmark] public object AdxHub() => Stream(static (barHub, _) => barHub.ToAdxHub(n));
    [Benchmark] public object AlligatorHub() => Stream(static (barHub, _) => barHub.ToAlligatorHub());
    [Benchmark] public object AlmaHub() => Stream(static (barHub, _) => barHub.ToAlmaHub(9, 0.85, 6));
    [Benchmark] public object AroonHub() => Stream(static (barHub, _) => barHub.ToAroonHub());
    [Benchmark] public object AtrHub() => Stream(static (barHub, _) => barHub.ToAtrHub(n));
    [Benchmark] public object AtrStopHub() => Stream(static (barHub, _) => barHub.ToAtrStopHub());
    [Benchmark] public object AwesomeHub() => Stream(static (barHub, _) => barHub.ToAwesomeHub());
    [Benchmark] public object BetaAllHub() => Stream(static (barHub, barHubOther) => barHub.ToBetaHub(barHubOther, 20, BetaType.All));
    [Benchmark] public object BetaHub() => Stream(static (barHub, barHubOther) => barHub.ToBetaHub(barHubOther, 20, BetaType.Standard));
    [Benchmark] public object BollingerBandsHub() => Stream(static (barHub, _) => barHub.ToBollingerBandsHub(20, 2));
    [Benchmark] public object BopHub() => Stream(static (barHub, _) => barHub.ToBopHub(n));
    [Benchmark] public object CciHub() => Stream(static (barHub, _) => barHub.ToCciHub(n));
    [Benchmark] public object ChaikinOscHub() => Stream(static (barHub, _) => barHub.ToChaikinOscHub());
    [Benchmark] public object ChandelierHub() => Stream(static (barHub, _) => barHub.ToChandelierHub());
    [Benchmark] public object ChopHub() => Stream(static (barHub, _) => barHub.ToChopHub(n));
    [Benchmark] public object CmfHub() => Stream(static (barHub, _) => barHub.ToCmfHub(n));
    [Benchmark] public object CmoHub() => Stream(static (barHub, _) => barHub.ToCmoHub(n));
    [Benchmark] public object ConnorsRsiHub() => Stream(static (barHub, _) => barHub.ToConnorsRsiHub(3, 2, 100));
    [Benchmark] public object CorrelationHub() => Stream(static (barHub, barHubOther) => barHub.ToCorrelationHub(barHubOther, 20));
    [Benchmark] public object DemaHub() => Stream(static (barHub, _) => barHub.ToDemaHub(n));
    [Benchmark] public object DojiHub() => Stream(static (barHub, _) => barHub.ToDojiHub());
    [Benchmark] public object DonchianHub() => Stream(static (barHub, _) => barHub.ToDonchianHub(20));
    [Benchmark] public object DpoHub() => Stream(static (barHub, _) => barHub.ToDpoHub(n));
    [Benchmark] public object DynamicHub() => Stream(static (barHub, _) => barHub.ToDynamicHub(n));
    [Benchmark] public object ElderRayHub() => Stream(static (barHub, _) => barHub.ToElderRayHub(13));
    [Benchmark] public object EmaHub() => Stream(static (barHub, _) => barHub.ToEmaHub(20));
    [Benchmark] public object EpmaHub() => Stream(static (barHub, _) => barHub.ToEpmaHub(n));
    [Benchmark] public object FisherTransformHub() => Stream(static (barHub, _) => barHub.ToFisherTransformHub(10));
    [Benchmark] public object FcbHub() => Stream(static (barHub, _) => barHub.ToFcbHub(2));
    [Benchmark] public object FractalHub() => Stream(static (barHub, _) => barHub.ToFractalHub());
    [Benchmark] public object ForceIndexHub() => Stream(static (barHub, _) => barHub.ToForceIndexHub(2));
    [Benchmark] public object GatorHub() => Stream(static (barHub, _) => barHub.ToGatorHub());
    [Benchmark] public object HammerHub() => Stream(static (barHub, _) => barHub.ToHammerHub());
    [Benchmark] public object HmaHub() => Stream(static (barHub, _) => barHub.ToHmaHub(n));
    [Benchmark] public object HeikinAshiHub() => Stream(static (barHub, _) => barHub.ToHeikinAshiHub());
    [Benchmark] public object HtTrendlineHub() => Stream(static (barHub, _) => barHub.ToHtTrendlineHub());
    [Benchmark] public object HurstHub() => Stream(static (barHub, _) => barHub.ToHurstHub(100));
    [Benchmark] public object IchimokuHub() => Stream(static (barHub, _) => barHub.ToIchimokuHub());
    [Benchmark] public object IndyMathPlusHub() => Stream(static (barHub, _) => barHub.Plus(1));
    [Benchmark] public object IndyMathMinusHub() => Stream(static (barHub, _) => barHub.Minus(1));
    [Benchmark] public object IndyMathTimesHub() => Stream(static (barHub, _) => barHub.Times(2));
    [Benchmark] public object IndyMathDividedByHub() => Stream(static (barHub, _) => barHub.DividedBy(2));
    [Benchmark] public object IndyMathPlusPercentHub() => Stream(static (barHub, _) => barHub.PlusPercent(2.5));
    [Benchmark] public object IndyMathRollingMaxHub() => Stream(static (barHub, _) => barHub.RollingMax(20));
    [Benchmark] public object IndyMathRollingMinHub() => Stream(static (barHub, _) => barHub.RollingMin(20));
    [Benchmark] public object IndyMathRollingMedianHub() => Stream(static (barHub, _) => barHub.RollingMedian(20));
    [Benchmark] public object IndyMathPlusSeriesHub() => Stream(static (barHub, barHubOther) => barHubOther.Plus(barHub));
    [Benchmark] public object IndyMathMinusSeriesHub() => Stream(static (barHub, barHubOther) => barHubOther.Minus(barHub));
    [Benchmark] public object IndyMathTimesSeriesHub() => Stream(static (barHub, barHubOther) => barHubOther.Times(barHub));
    [Benchmark] public object IndyMathDividedBySeriesHub() => Stream(static (barHub, barHubOther) => barHubOther.DividedBy(barHub));
    [Benchmark] public object IndyMathMaxWithHub() => Stream(static (barHub, barHubOther) => barHubOther.MaxWith(barHub));
    [Benchmark] public object IndyMathMinWithHub() => Stream(static (barHub, barHubOther) => barHubOther.MinWith(barHub));
    [Benchmark] public object InvertedHammerHub() => Stream(static (barHub, _) => barHub.ToInvertedHammerHub());
    [Benchmark] public object KamaHub() => Stream(static (barHub, _) => barHub.ToKamaHub(10, 2, 30));
    [Benchmark] public object KvoHub() => Stream(static (barHub, _) => barHub.ToKvoHub(34, 55, 13));
    [Benchmark] public object KeltnerHub() => Stream(static (barHub, _) => barHub.ToKeltnerHub(20, 2, 10));
    [Benchmark] public object MacdHub() => Stream(static (barHub, _) => barHub.ToMacdHub(12, 26, 9));
    [Benchmark] public object MaEnvelopesHub() => Stream(static (barHub, _) => barHub.ToMaEnvelopesHub(20, 2.5, MaType.SMA));
    [Benchmark] public object MamaHub() => Stream(static (barHub, _) => barHub.ToMamaHub(0.5, 0.05));
    [Benchmark] public object MfiHub() => Stream(static (barHub, _) => barHub.ToMfiHub(14));
    [Benchmark] public object MarubozuHub() => Stream(static (barHub, _) => barHub.ToMarubozuHub(95));
    [Benchmark] public object ObvHub() => Stream(static (barHub, _) => barHub.ToObvHub());
    [Benchmark] public object ParabolicSarHub() => Stream(static (barHub, _) => barHub.ToParabolicSarHub());
    [Benchmark] public object PivotPointsHub() => Stream(static (barHub, _) => barHub.ToPivotPointsHub(BarInterval.Month, PivotPointType.Standard));
    [Benchmark] public object PivotsHub() => Stream(static (barHub, _) => barHub.ToPivotsHub(2, 2, 20));
    [Benchmark] public object PmoHub() => Stream(static (barHub, _) => barHub.ToPmoHub(35, 20, 10));
    [Benchmark] public object PrsHub() => Stream(static (barHub, barHubOther) => barHub.ToPrsHub(barHubOther));
    [Benchmark] public object PvoHub() => Stream(static (barHub, _) => barHub.ToPvoHub());
    [Benchmark] public object BarHub() => Stream(static (barHub, _) => barHub.ToBarHub());
    [Benchmark] public object BarPartHub() => Stream(static (barHub, _) => barHub.ToBarPartHub(CandlePart.OHL3));
    [Benchmark] public object RenkoHub() => Stream(static (barHub, _) => barHub.ToRenkoHub(2.5m));
    [Benchmark] public object RocHub() => Stream(static (barHub, _) => barHub.ToRocHub(20));
    [Benchmark] public object RocWbHub() => Stream(static (barHub, _) => barHub.ToRocWbHub(20, 5, 5));
    [Benchmark] public object RollingPivotsHub() => Stream(static (barHub, _) => barHub.ToRollingPivotsHub(20, 0, PivotPointType.Standard));
    [Benchmark] public object RsiHub() => Stream(static (barHub, _) => barHub.ToRsiHub(n));
    [Benchmark] public object SlopeHub() => Stream(static (barHub, _) => barHub.ToSlopeHub(n));
    [Benchmark] public object SmaHub() => Stream(static (barHub, _) => barHub.ToSmaHub(n));
    [Benchmark] public object SmiHub() => Stream(static (barHub, _) => barHub.ToSmiHub(13, 25, 2, 3));
    [Benchmark] public object SmaAnalysisHub() => Stream(static (barHub, _) => barHub.ToSmaAnalysisHub(n));
    [Benchmark] public object SmmaHub() => Stream(static (barHub, _) => barHub.ToSmmaHub(n));
    [Benchmark] public object StarcBandsHub() => Stream(static (barHub, _) => barHub.ToStarcBandsHub(5, 2, 10));
    [Benchmark] public object StcHub() => Stream(static (barHub, _) => barHub.ToStcHub(10, 23, 50));
    [Benchmark] public object StdDevHub() => Stream(static (barHub, _) => barHub.ToStdDevHub(n));
    [Benchmark] public object StochHub() => Stream(static (barHub, _) => barHub.ToStochHub(n, 3, 3));
    [Benchmark] public object StochRsiHub() => Stream(static (barHub, _) => barHub.ToStochRsiHub(n, n, 3, 1));
    [Benchmark] public object SuperTrendHub() => Stream(static (barHub, _) => barHub.ToSuperTrendHub(10, 3));
    [Benchmark] public object T3Hub() => Stream(static (barHub, _) => barHub.ToT3Hub(5, 0.7));
    [Benchmark] public object TemaHub() => Stream(static (barHub, _) => barHub.ToTemaHub(n));
    [Benchmark] public object TrHub() => Stream(static (barHub, _) => barHub.ToTrHub());
    [Benchmark] public object TrixHub() => Stream(static (barHub, _) => barHub.ToTrixHub(n));
    [Benchmark] public object TsiHub() => Stream(static (barHub, _) => barHub.ToTsiHub(25, 13, 7));
    [Benchmark] public object UlcerIndexHub() => Stream(static (barHub, _) => barHub.ToUlcerIndexHub(n));
    [Benchmark] public object UltimateHub() => Stream(static (barHub, _) => barHub.ToUltimateHub(7, n, 28));
    [Benchmark] public object VolatilityStopHub() => Stream(static (barHub, _) => barHub.ToVolatilityStopHub(7, 3));
    [Benchmark] public object VortexHub() => Stream(static (barHub, _) => barHub.ToVortexHub(n));
    [Benchmark] public object VwapHub() => Stream(static (barHub, _) => barHub.ToVwapHub());
    [Benchmark] public object VwmaHub() => Stream(static (barHub, _) => barHub.ToVwmaHub(n));
    [Benchmark] public object WilliamsRHub() => Stream(static (barHub, _) => barHub.ToWilliamsRHub());
    [Benchmark] public object WmaHub() => Stream(static (barHub, _) => barHub.ToWmaHub(n));
}
