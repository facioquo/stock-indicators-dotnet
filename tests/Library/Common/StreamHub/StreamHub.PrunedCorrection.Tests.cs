namespace Observables;

/// <summary>
/// Prune-stable rollback for every stream hub: each one corrects a bar in a
/// pruned cache, at the head and partway in, and must hold the results of a
/// hub fed the corrected bars in order, then keep matching as more bars arrive.
/// </summary>
/// <remarks>
/// Add a row for each new stream hub.
/// </remarks>
[TestClass]
public class PrunedCorrection : TestBase
{
    private const int CacheSize = 150;
    private const int Total = 400;
    private const int LaterBars = 5;

    // name, hub factory; the factory takes any bar provider, so AfterRenko runs the same rows
    public static IEnumerable<object[]> Hubs =>
    [
        ["EMA", static (IBarProvider<IBar> s) => s.ToEmaHub(14).Results],
        ["DEMA", static (IBarProvider<IBar> s) => s.ToDemaHub(14).Results],
        ["TEMA", static (IBarProvider<IBar> s) => s.ToTemaHub(20).Results],
        ["TRIX", static (IBarProvider<IBar> s) => s.ToTrixHub(14).Results],
        ["T3", static (IBarProvider<IBar> s) => s.ToT3Hub(5, 0.7).Results],
        ["MACD", static (IBarProvider<IBar> s) => s.ToMacdHub(12, 26, 9).Results],
        ["PVO", static (IBarProvider<IBar> s) => s.ToPvoHub(12, 26, 9).Results],
        ["PMO", static (IBarProvider<IBar> s) => s.ToPmoHub(35, 20, 10).Results],
        ["KAMA", static (IBarProvider<IBar> s) => s.ToKamaHub(10, 2, 30).Results],
        ["ElderRay", static (IBarProvider<IBar> s) => s.ToElderRayHub(13).Results],
        ["ForceIndex", static (IBarProvider<IBar> s) => s.ToForceIndexHub(13).Results],
        ["Keltner", static (IBarProvider<IBar> s) => s.ToKeltnerHub(20, 2, 10).Results],
        ["TSI", static (IBarProvider<IBar> s) => s.ToTsiHub(25, 13, 7).Results],
        ["STC", static (IBarProvider<IBar> s) => s.ToStcHub(10, 23, 50).Results],
        ["ChaikinOsc", static (IBarProvider<IBar> s) => s.ToChaikinOscHub(3, 10).Results],
        ["KVO", static (IBarProvider<IBar> s) => s.ToKvoHub(34, 55, 13).Results],
        ["Dynamic", static (IBarProvider<IBar> s) => s.ToDynamicHub(14, 0.6).Results],
        ["Alligator", static (IBarProvider<IBar> s) => s.ToAlligatorHub().Results],
        ["Gator", static (IBarProvider<IBar> s) => s.ToGatorHub().Results],
        ["StarcBands", static (IBarProvider<IBar> s) => s.ToStarcBandsHub(5, 2, 10).Results],
        ["MAMA", static (IBarProvider<IBar> s) => s.ToMamaHub(0.5, 0.05).Results],
        ["HtTrendline", static (IBarProvider<IBar> s) => s.ToHtTrendlineHub().Results],
        ["SMI", static (IBarProvider<IBar> s) => s.ToSmiHub(13, 25, 2, 9).Results],
        ["ATR", static (IBarProvider<IBar> s) => s.ToAtrHub(14).Results],
        ["AtrStop", static (IBarProvider<IBar> s) => s.ToAtrStopHub(21, 3).Results],
        ["ADX", static (IBarProvider<IBar> s) => s.ToAdxHub(14).Results],
        ["RSI", static (IBarProvider<IBar> s) => s.ToRsiHub(14).Results],
        ["SMMA", static (IBarProvider<IBar> s) => s.ToSmmaHub(14).Results],
        ["CMO", static (IBarProvider<IBar> s) => s.ToCmoHub(14).Results],
        ["MFI", static (IBarProvider<IBar> s) => s.ToMfiHub(14).Results],
        ["StochRsi", static (IBarProvider<IBar> s) => s.ToStochRsiHub(14, 14, 3, 1).Results],
        ["ConnorsRsi", static (IBarProvider<IBar> s) => s.ToConnorsRsiHub(3, 2, 100).Results],
        ["SuperTrend", static (IBarProvider<IBar> s) => s.ToSuperTrendHub(10, 3).Results],
        ["Chandelier", static (IBarProvider<IBar> s) => s.ToChandelierHub(22, 3).Results],
        ["VolatilityStop", static (IBarProvider<IBar> s) => s.ToVolatilityStopHub(7, 3).Results],
        ["OBV", static (IBarProvider<IBar> s) => s.ToObvHub().Results],
        ["ADL", static (IBarProvider<IBar> s) => s.ToAdlHub().Results],
        ["HeikinAshi", static (IBarProvider<IBar> s) => s.ToHeikinAshiHub().Results],
        ["ParabolicSar", static (IBarProvider<IBar> s) => s.ToParabolicSarHub(0.02, 0.2).Results],
        ["FisherTransform", static (IBarProvider<IBar> s) => s.ToFisherTransformHub(10).Results],
        ["EPMA", static (IBarProvider<IBar> s) => s.ToEpmaHub(10).Results],
        ["Slope", static (IBarProvider<IBar> s) => s.ToSlopeHub(14).Results],
        ["PivotPoints", static (IBarProvider<IBar> s) => s.ToPivotPointsHub().Results],
        ["Pivots", static (IBarProvider<IBar> s) => s.ToPivotsHub(2, 2, 20).Results],
        ["Fractal", static (IBarProvider<IBar> s) => s.ToFractalHub(2).Results],
        ["SMA", static (IBarProvider<IBar> s) => s.ToSmaHub(14).Results],
        ["WMA", static (IBarProvider<IBar> s) => s.ToWmaHub(14).Results],
        ["HMA", static (IBarProvider<IBar> s) => s.ToHmaHub(14).Results],
        ["ALMA", static (IBarProvider<IBar> s) => s.ToAlmaHub(9, 0.85, 6).Results],
        ["VWMA", static (IBarProvider<IBar> s) => s.ToVwmaHub(14).Results],
        ["BollingerBands", static (IBarProvider<IBar> s) => s.ToBollingerBandsHub(20, 2).Results],
        ["StdDev", static (IBarProvider<IBar> s) => s.ToStdDevHub(14).Results],
        ["ROC", static (IBarProvider<IBar> s) => s.ToRocHub(14).Results],
        ["RocWb", static (IBarProvider<IBar> s) => s.ToRocWbHub(20, 5, 5).Results],
        ["CCI", static (IBarProvider<IBar> s) => s.ToCciHub(20).Results],
        ["CMF", static (IBarProvider<IBar> s) => s.ToCmfHub(20).Results],
        ["Chop", static (IBarProvider<IBar> s) => s.ToChopHub(14).Results],
        ["Donchian", static (IBarProvider<IBar> s) => s.ToDonchianHub(20).Results],
        ["FCB", static (IBarProvider<IBar> s) => s.ToFcbHub(2).Results],
        ["Aroon", static (IBarProvider<IBar> s) => s.ToAroonHub(25).Results],
        ["Hurst", static (IBarProvider<IBar> s) => s.ToHurstHub(100).Results],
        ["UlcerIndex", static (IBarProvider<IBar> s) => s.ToUlcerIndexHub(14).Results],
        ["Ultimate", static (IBarProvider<IBar> s) => s.ToUltimateHub(7, 14, 28).Results],
        ["DPO", static (IBarProvider<IBar> s) => s.ToDpoHub(14).Results],
        ["SmaAnalysis", static (IBarProvider<IBar> s) => s.ToSmaAnalysisHub(14).Results],
        ["MaEnvelopes", static (IBarProvider<IBar> s) => s.ToMaEnvelopesHub(14, 2.5).Results],
        ["BOP", static (IBarProvider<IBar> s) => s.ToBopHub(14).Results],
        ["Awesome", static (IBarProvider<IBar> s) => s.ToAwesomeHub(5, 34).Results],
        ["RollingPivots", static (IBarProvider<IBar> s) => s.ToRollingPivotsHub(20, 0).Results],
        ["Ichimoku", static (IBarProvider<IBar> s) => s.ToIchimokuHub(9, 26, 52).Results],
        ["TR", static (IBarProvider<IBar> s) => s.ToTrHub().Results],
        ["VWAP", static (IBarProvider<IBar> s) => s.ToVwapHub().Results],
        ["Stoch", static (IBarProvider<IBar> s) => s.ToStochHub(14, 3, 3).Results],
        ["WilliamsR", static (IBarProvider<IBar> s) => s.ToWilliamsRHub(14).Results],
        ["Vortex", static (IBarProvider<IBar> s) => s.ToVortexHub(14).Results],
        ["RollingMax", static (IBarProvider<IBar> s) => s.RollingMax(14).Results],
        ["RollingMin", static (IBarProvider<IBar> s) => s.RollingMin(14).Results],
        ["RollingMedian", static (IBarProvider<IBar> s) => s.RollingMedian(14).Results],
        ["ScalarMath", static (IBarProvider<IBar> s) => s.PlusPercent(-2.5).Results],
        ["PairMath", static (IBarProvider<IBar> s) => s.Minus(s.ToSmaHub(5)).Results],
        ["BarPart", static (IBarProvider<IBar> s) => s.ToBarPartHub(CandlePart.HL2).Results],
        ["Doji", static (IBarProvider<IBar> s) => s.ToDojiHub().Results],
        ["Marubozu", static (IBarProvider<IBar> s) => s.ToMarubozuHub().Results],
        ["Beta", static (IBarProvider<IBar> s) => s.ToBetaHub(s.ToEmaHub(5), 20).Results],
        ["Correlation", static (IBarProvider<IBar> s) => s.ToCorrelationHub(s.ToEmaHub(5), 20).Results],
        ["PRS", static (IBarProvider<IBar> s) => s.ToPrsHub(s.ToEmaHub(5), 20).Results],
        ["Renko", static (IBarProvider<IBar> s) => s.ToRenkoHub(2.5m).Results],
    ];

    [TestMethod]
    [DynamicData(nameof(Hubs))]
    public void HeadCorrection_MatchesInOrderHub(
        string name, Func<BarHub, IReadOnlyList<ISeries>> attach)
    {
        ArgumentNullException.ThrowIfNull(attach);
        AssertCorrection(name, attach, cacheOffset: 0);
    }

    [TestMethod]
    [DynamicData(nameof(Hubs))]
    public void MidCacheCorrection_MatchesInOrderHub(
        string name, Func<BarHub, IReadOnlyList<ISeries>> attach)
    {
        ArgumentNullException.ThrowIfNull(attach);
        AssertCorrection(name, attach, cacheOffset: 12);
    }

    private static void AssertCorrection(
        string name, Func<BarHub, IReadOnlyList<ISeries>> attach, int cacheOffset)
    {
        List<Bar> originals = Bars.Take(Total).ToList();

        BarHub subjectSource = new(maxCacheSize: CacheSize);
        IReadOnlyList<ISeries> subject = attach(subjectSource);
        subjectSource.Add(originals);

        Bar target = (Bar)subjectSource.Results[cacheOffset];
        int index = originals.FindIndex(b => b.Timestamp == target.Timestamp);

        Bar corrected = target with {
            High = target.High * 1.02m,
            Close = target.Close * 1.01m,
            Volume = target.Volume * 1.1m
        };
        subjectSource.Add(corrected);

        List<Bar> correctedBars = [.. originals];
        correctedBars[index] = corrected;

        BarHub oracleSource = new(maxCacheSize: CacheSize);
        IReadOnlyList<ISeries> oracle = attach(oracleSource);
        oracleSource.Add(correctedBars);

        bool sameAtCorrection = subject.SequenceEqual(oracle);

        // stream on past the correction, so the next prunes run from the rolled-back state
        List<Bar> later = Bars.Skip(Total).Take(LaterBars).ToList();
        subjectSource.Add(later);
        oracleSource.Add(later);

        bool sameAfterLaterBars = subject.SequenceEqual(oracle);

        subjectSource.EndTransmission();
        oracleSource.EndTransmission();

        sameAtCorrection.Should().BeTrue($"{name} must rebuild a pruned correction exactly");
        sameAfterLaterBars.Should().BeTrue($"{name} must keep streaming exactly after the rebuild");
    }
}
