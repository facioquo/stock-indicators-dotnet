namespace Performance;

// STREAM-STYLE INDICATORS

[ShortRunJob, WarmupCount(5), IterationCount(5)]
public class StreamIndicators
{
    private static readonly IReadOnlyList<Bar> q = Data.GetDefault();
    private static readonly IReadOnlyList<Bar> o = Data.GetCompare();
    private const int n = 14;

    private readonly BarHub barHub = new();      // prepopulated
    private readonly BarHub barHubOther = new(); // for correlation, beta, etc.

    /* SETUP/CLEANUP - runs before and after each.
     *
     * This Setup implies that each benchmark
     * will start with a prepopulated observable
     * BarHub provider.
     *
     * We do this because we want to measure
     * the performance of observer methods
     * without the overhead of the provider. */

    [GlobalSetup]
    public void Setup()
    {
        barHub.Add(q);
        barHubOther.Add(o);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        barHub.EndTransmission();
        barHub.Cache.Clear();

        barHubOther.EndTransmission();
        barHubOther.Cache.Clear();
    }

    // BENCHMARKS

    /* Parameter arguments should match the Perf.Series.cs equivalents */

    [Benchmark] public object AdlHub() => barHub.ToAdlHub().DetachedResults();
    [Benchmark] public object AdxHub() => barHub.ToAdxHub(n).DetachedResults();
    [Benchmark] public object AlligatorHub() => barHub.ToAlligatorHub().DetachedResults();
    [Benchmark] public object AlmaHub() => barHub.ToAlmaHub(9, 0.85, 6).DetachedResults();
    [Benchmark] public object AroonHub() => barHub.ToAroonHub().DetachedResults();
    [Benchmark] public object AtrHub() => barHub.ToAtrHub(n).DetachedResults();
    [Benchmark] public object AtrStopHub() => barHub.ToAtrStopHub().DetachedResults();
    [Benchmark] public object AwesomeHub() => barHub.ToAwesomeHub().DetachedResults();
    [Benchmark] public object BetaAllHub() => barHub.ToBetaHub(barHubOther, 20, BetaType.All).DetachedResults();
    [Benchmark] public object BetaHub() => barHub.ToBetaHub(barHubOther, 20, BetaType.Standard).DetachedResults();
    [Benchmark] public object BollingerBandsHub() => barHub.ToBollingerBandsHub(20, 2).DetachedResults();
    [Benchmark] public object BopHub() => barHub.ToBopHub(n).DetachedResults();
    [Benchmark] public object CciHub() => barHub.ToCciHub(n).DetachedResults();
    [Benchmark] public object ChaikinOscHub() => barHub.ToChaikinOscHub().DetachedResults();
    [Benchmark] public object ChandelierHub() => barHub.ToChandelierHub().DetachedResults();
    [Benchmark] public object ChopHub() => barHub.ToChopHub(n).DetachedResults();
    [Benchmark] public object CmfHub() => barHub.ToCmfHub(n).DetachedResults();
    [Benchmark] public object CmoHub() => barHub.ToCmoHub(n).DetachedResults();
    [Benchmark] public object ConnorsRsiHub() => barHub.ToConnorsRsiHub(3, 2, 100).DetachedResults();
    [Benchmark] public object CorrelationHub() => barHub.ToCorrelationHub(barHubOther, 20).DetachedResults();
    [Benchmark] public object DemaHub() => barHub.ToDemaHub(n).DetachedResults();
    [Benchmark] public object DojiHub() => barHub.ToDojiHub().DetachedResults();
    [Benchmark] public object DonchianHub() => barHub.ToDonchianHub(20).DetachedResults();
    [Benchmark] public object DpoHub() => barHub.ToDpoHub(n).DetachedResults();
    [Benchmark] public object DynamicHub() => barHub.ToDynamicHub(n).DetachedResults();
    [Benchmark] public object ElderRayHub() => barHub.ToElderRayHub(13).DetachedResults();
    [Benchmark] public object EmaHub() => barHub.ToEmaHub(20).DetachedResults();
    [Benchmark] public object EpmaHub() => barHub.ToEpmaHub(n).DetachedResults();
    [Benchmark] public object FisherTransformHub() => barHub.ToFisherTransformHub(10).DetachedResults();
    [Benchmark] public object FcbHub() => barHub.ToFcbHub(2).DetachedResults();
    [Benchmark] public object FractalHub() => barHub.ToFractalHub().DetachedResults();
    [Benchmark] public object ForceIndexHub() => barHub.ToForceIndexHub(2).DetachedResults();
    [Benchmark] public object GatorHub() => barHub.ToGatorHub().DetachedResults();
    [Benchmark] public object HammerHub() => barHub.ToHammerHub().DetachedResults();
    [Benchmark] public object HmaHub() => barHub.ToHmaHub(n).DetachedResults();
    [Benchmark] public object HeikinAshiHub() => barHub.ToHeikinAshiHub().DetachedResults();
    [Benchmark] public object HtTrendlineHub() => barHub.ToHtTrendlineHub().DetachedResults();
    [Benchmark] public object HurstHub() => barHub.ToHurstHub(100).DetachedResults();
    [Benchmark] public object IchimokuHub() => barHub.ToIchimokuHub().DetachedResults();
    [Benchmark] public object IndyMathPlusHub() => barHub.Plus(1).DetachedResults();
    [Benchmark] public object IndyMathMinusHub() => barHub.Minus(1).DetachedResults();
    [Benchmark] public object IndyMathTimesHub() => barHub.Times(2).DetachedResults();
    [Benchmark] public object IndyMathDividedByHub() => barHub.DividedBy(2).DetachedResults();
    [Benchmark] public object IndyMathPlusPercentHub() => barHub.PlusPercent(2.5).DetachedResults();
    [Benchmark] public object IndyMathRollingMaxHub() => barHub.RollingMax(20).DetachedResults();
    [Benchmark] public object IndyMathRollingMinHub() => barHub.RollingMin(20).DetachedResults();
    [Benchmark] public object IndyMathRollingMedianHub() => barHub.RollingMedian(20).DetachedResults();
    [Benchmark] public object IndyMathPlusSeriesHub() => barHubOther.Plus(barHub).DetachedResults();
    [Benchmark] public object IndyMathMinusSeriesHub() => barHubOther.Minus(barHub).DetachedResults();
    [Benchmark] public object IndyMathTimesSeriesHub() => barHubOther.Times(barHub).DetachedResults();
    [Benchmark] public object IndyMathDividedBySeriesHub() => barHubOther.DividedBy(barHub).DetachedResults();
    [Benchmark] public object IndyMathMaxWithHub() => barHubOther.MaxWith(barHub).DetachedResults();
    [Benchmark] public object IndyMathMinWithHub() => barHubOther.MinWith(barHub).DetachedResults();
    [Benchmark] public object InvertedHammerHub() => barHub.ToInvertedHammerHub().DetachedResults();
    [Benchmark] public object KamaHub() => barHub.ToKamaHub(10, 2, 30).DetachedResults();
    [Benchmark] public object KvoHub() => barHub.ToKvoHub(34, 55, 13).DetachedResults();
    [Benchmark] public object KeltnerHub() => barHub.ToKeltnerHub(20, 2, 10).DetachedResults();
    [Benchmark] public object MacdHub() => barHub.ToMacdHub(12, 26, 9).DetachedResults();
    [Benchmark] public object MaEnvelopesHub() => barHub.ToMaEnvelopesHub(20, 2.5, MaType.SMA).DetachedResults();
    [Benchmark] public object MamaHub() => barHub.ToMamaHub(0.5, 0.05).DetachedResults();
    [Benchmark] public object MfiHub() => barHub.ToMfiHub(14).DetachedResults();
    [Benchmark] public object MarubozuHub() => barHub.ToMarubozuHub(95).DetachedResults();
    [Benchmark] public object ObvHub() => barHub.ToObvHub().DetachedResults();
    [Benchmark] public object ParabolicSarHub() => barHub.ToParabolicSarHub().DetachedResults();
    [Benchmark] public object PivotPointsHub() => barHub.ToPivotPointsHub(BarInterval.Month, PivotPointType.Standard).DetachedResults();
    [Benchmark] public object PivotsHub() => barHub.ToPivotsHub(2, 2, 20).DetachedResults();
    [Benchmark] public object PmoHub() => barHub.ToPmoHub(35, 20, 10).DetachedResults();
    [Benchmark] public object PrsHub() => barHub.ToPrsHub(barHubOther).DetachedResults();
    [Benchmark] public object PvoHub() => barHub.ToPvoHub().DetachedResults();
    [Benchmark] public object BarHub() => barHub.ToBarHub().DetachedResults();
    [Benchmark] public object BarPartHub() => barHub.ToBarPartHub(CandlePart.OHL3).DetachedResults();
    [Benchmark] public object RenkoHub() => barHub.ToRenkoHub(2.5m).DetachedResults();
    [Benchmark] public object RocHub() => barHub.ToRocHub(20).DetachedResults();
    [Benchmark] public object RocWbHub() => barHub.ToRocWbHub(20, 5, 5).DetachedResults();
    [Benchmark] public object RollingPivotsHub() => barHub.ToRollingPivotsHub(20, 0, PivotPointType.Standard).DetachedResults();
    [Benchmark] public object RsiHub() => barHub.ToRsiHub(n).DetachedResults();
    [Benchmark] public object SlopeHub() => barHub.ToSlopeHub(n).DetachedResults();
    [Benchmark] public object SmaHub() => barHub.ToSmaHub(n).DetachedResults();
    [Benchmark] public object SmiHub() => barHub.ToSmiHub(13, 25, 2, 3).DetachedResults();
    [Benchmark] public object SmaAnalysisHub() => barHub.ToSmaAnalysisHub(n).DetachedResults();
    [Benchmark] public object SmmaHub() => barHub.ToSmmaHub(n).DetachedResults();
    [Benchmark] public object StarcBandsHub() => barHub.ToStarcBandsHub(5, 2, 10).DetachedResults();
    [Benchmark] public object StcHub() => barHub.ToStcHub(10, 23, 50).DetachedResults();
    [Benchmark] public object StdDevHub() => barHub.ToStdDevHub(n).DetachedResults();
    [Benchmark] public object StochHub() => barHub.ToStochHub(n, 3, 3).DetachedResults();
    [Benchmark] public object StochRsiHub() => barHub.ToStochRsiHub(n, n, 3, 1).DetachedResults();
    [Benchmark] public object SuperTrendHub() => barHub.ToSuperTrendHub(10, 3).DetachedResults();
    [Benchmark] public object T3Hub() => barHub.ToT3Hub(5, 0.7).DetachedResults();
    [Benchmark] public object TemaHub() => barHub.ToTemaHub(n).DetachedResults();
    [Benchmark] public object TrHub() => barHub.ToTrHub().DetachedResults();
    [Benchmark] public object TrixHub() => barHub.ToTrixHub(n).DetachedResults();
    [Benchmark] public object TsiHub() => barHub.ToTsiHub(25, 13, 7).DetachedResults();
    [Benchmark] public object UlcerIndexHub() => barHub.ToUlcerIndexHub(n).DetachedResults();
    [Benchmark] public object UltimateHub() => barHub.ToUltimateHub(7, n, 28).DetachedResults();
    [Benchmark] public object VolatilityStopHub() => barHub.ToVolatilityStopHub(7, 3).DetachedResults();
    [Benchmark] public object VortexHub() => barHub.ToVortexHub(n).DetachedResults();
    [Benchmark] public object VwapHub() => barHub.ToVwapHub().DetachedResults();
    [Benchmark] public object VwmaHub() => barHub.ToVwmaHub(n).DetachedResults();
    [Benchmark] public object WilliamsRHub() => barHub.ToWilliamsRHub().DetachedResults();
    [Benchmark] public object WmaHub() => barHub.ToWmaHub(n).DetachedResults();
}
