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

    // name, hub factory
    public static IEnumerable<object[]> Hubs =>
    [
        ["EMA", static (BarHub s) => s.ToEmaHub(14).Results],
        ["DEMA", static (BarHub s) => s.ToDemaHub(14).Results],
        ["TEMA", static (BarHub s) => s.ToTemaHub(20).Results],
        ["TRIX", static (BarHub s) => s.ToTrixHub(14).Results],
        ["T3", static (BarHub s) => s.ToT3Hub(5, 0.7).Results],
        ["MACD", static (BarHub s) => s.ToMacdHub(12, 26, 9).Results],
        ["PVO", static (BarHub s) => s.ToPvoHub(12, 26, 9).Results],
        ["PMO", static (BarHub s) => s.ToPmoHub(35, 20, 10).Results],
        ["KAMA", static (BarHub s) => s.ToKamaHub(10, 2, 30).Results],
        ["ElderRay", static (BarHub s) => s.ToElderRayHub(13).Results],
        ["ForceIndex", static (BarHub s) => s.ToForceIndexHub(13).Results],
        ["Keltner", static (BarHub s) => s.ToKeltnerHub(20, 2, 10).Results],
        ["TSI", static (BarHub s) => s.ToTsiHub(25, 13, 7).Results],
        ["STC", static (BarHub s) => s.ToStcHub(10, 23, 50).Results],
        ["ChaikinOsc", static (BarHub s) => s.ToChaikinOscHub(3, 10).Results],
        ["KVO", static (BarHub s) => s.ToKvoHub(34, 55, 13).Results],
        ["Dynamic", static (BarHub s) => s.ToDynamicHub(14, 0.6).Results],
        ["Alligator", static (BarHub s) => s.ToAlligatorHub().Results],
        ["Gator", static (BarHub s) => s.ToGatorHub().Results],
        ["StarcBands", static (BarHub s) => s.ToStarcBandsHub(5, 2, 10).Results],
        ["MAMA", static (BarHub s) => s.ToMamaHub(0.5, 0.05).Results],
        ["HtTrendline", static (BarHub s) => s.ToHtTrendlineHub().Results],
        ["SMI", static (BarHub s) => s.ToSmiHub(13, 25, 2, 9).Results],
        ["ATR", static (BarHub s) => s.ToAtrHub(14).Results],
        ["AtrStop", static (BarHub s) => s.ToAtrStopHub(21, 3).Results],
        ["ADX", static (BarHub s) => s.ToAdxHub(14).Results],
        ["RSI", static (BarHub s) => s.ToRsiHub(14).Results],
        ["SMMA", static (BarHub s) => s.ToSmmaHub(14).Results],
        ["CMO", static (BarHub s) => s.ToCmoHub(14).Results],
        ["MFI", static (BarHub s) => s.ToMfiHub(14).Results],
        ["StochRsi", static (BarHub s) => s.ToStochRsiHub(14, 14, 3, 1).Results],
        ["ConnorsRsi", static (BarHub s) => s.ToConnorsRsiHub(3, 2, 100).Results],
        ["SuperTrend", static (BarHub s) => s.ToSuperTrendHub(10, 3).Results],
        ["Chandelier", static (BarHub s) => s.ToChandelierHub(22, 3).Results],
        ["VolatilityStop", static (BarHub s) => s.ToVolatilityStopHub(7, 3).Results],
        ["OBV", static (BarHub s) => s.ToObvHub().Results],
        ["ADL", static (BarHub s) => s.ToAdlHub().Results],
        ["HeikinAshi", static (BarHub s) => s.ToHeikinAshiHub().Results],
        ["ParabolicSar", static (BarHub s) => s.ToParabolicSarHub(0.02, 0.2).Results],
        ["FisherTransform", static (BarHub s) => s.ToFisherTransformHub(10).Results],
        ["EPMA", static (BarHub s) => s.ToEpmaHub(10).Results],
        ["Slope", static (BarHub s) => s.ToSlopeHub(14).Results],
        ["PivotPoints", static (BarHub s) => s.ToPivotPointsHub().Results],
        ["Pivots", static (BarHub s) => s.ToPivotsHub(2, 2, 20).Results],
        ["Fractal", static (BarHub s) => s.ToFractalHub(2).Results],
        ["SMA", static (BarHub s) => s.ToSmaHub(14).Results],
        ["WMA", static (BarHub s) => s.ToWmaHub(14).Results],
        ["HMA", static (BarHub s) => s.ToHmaHub(14).Results],
        ["ALMA", static (BarHub s) => s.ToAlmaHub(9, 0.85, 6).Results],
        ["VWMA", static (BarHub s) => s.ToVwmaHub(14).Results],
        ["BollingerBands", static (BarHub s) => s.ToBollingerBandsHub(20, 2).Results],
        ["StdDev", static (BarHub s) => s.ToStdDevHub(14).Results],
        ["ROC", static (BarHub s) => s.ToRocHub(14).Results],
        ["RocWb", static (BarHub s) => s.ToRocWbHub(20, 5, 5).Results],
        ["CCI", static (BarHub s) => s.ToCciHub(20).Results],
        ["CMF", static (BarHub s) => s.ToCmfHub(20).Results],
        ["Chop", static (BarHub s) => s.ToChopHub(14).Results],
        ["Donchian", static (BarHub s) => s.ToDonchianHub(20).Results],
        ["FCB", static (BarHub s) => s.ToFcbHub(2).Results],
        ["Aroon", static (BarHub s) => s.ToAroonHub(25).Results],
        ["Hurst", static (BarHub s) => s.ToHurstHub(100).Results],
        ["UlcerIndex", static (BarHub s) => s.ToUlcerIndexHub(14).Results],
        ["Ultimate", static (BarHub s) => s.ToUltimateHub(7, 14, 28).Results],
        ["DPO", static (BarHub s) => s.ToDpoHub(14).Results],
        ["SmaAnalysis", static (BarHub s) => s.ToSmaAnalysisHub(14).Results],
        ["MaEnvelopes", static (BarHub s) => s.ToMaEnvelopesHub(14, 2.5).Results],
        ["BOP", static (BarHub s) => s.ToBopHub(14).Results],
        ["Awesome", static (BarHub s) => s.ToAwesomeHub(5, 34).Results],
        ["RollingPivots", static (BarHub s) => s.ToRollingPivotsHub(20, 0).Results],
        ["Ichimoku", static (BarHub s) => s.ToIchimokuHub(9, 26, 52).Results],
        ["TR", static (BarHub s) => s.ToTrHub().Results],
        ["VWAP", static (BarHub s) => s.ToVwapHub().Results],
        ["Stoch", static (BarHub s) => s.ToStochHub(14, 3, 3).Results],
        ["WilliamsR", static (BarHub s) => s.ToWilliamsRHub(14).Results],
        ["Vortex", static (BarHub s) => s.ToVortexHub(14).Results],
        ["RollingMax", static (BarHub s) => s.RollingMax(14).Results],
        ["RollingMin", static (BarHub s) => s.RollingMin(14).Results],
        ["RollingMedian", static (BarHub s) => s.RollingMedian(14).Results],
        ["ScalarMath", static (BarHub s) => s.PlusPercent(-2.5).Results],
        ["PairMath", static (BarHub s) => s.Minus(s.ToSmaHub(5)).Results],
        ["BarPart", static (BarHub s) => s.ToBarPartHub(CandlePart.HL2).Results],
        ["Doji", static (BarHub s) => s.ToDojiHub().Results],
        ["Marubozu", static (BarHub s) => s.ToMarubozuHub().Results],
        ["Hammer", static (BarHub s) => s.ToHammerHub().Results],
        ["InvertedHammer", static (BarHub s) => s.ToInvertedHammerHub().Results],
        ["Beta", static (BarHub s) => s.ToBetaHub(s.ToEmaHub(5), 20).Results],
        ["Correlation", static (BarHub s) => s.ToCorrelationHub(s.ToEmaHub(5), 20).Results],
        ["PRS", static (BarHub s) => s.ToPrsHub(s.ToEmaHub(5), 20).Results],
        ["Renko", static (BarHub s) => s.ToRenkoHub(2.5m).Results],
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
