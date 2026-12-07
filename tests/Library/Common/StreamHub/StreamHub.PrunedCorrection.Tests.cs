namespace Observables;

/// <summary>
/// Acceptance harness for prune-stable rollback (#2154): each stream hub
/// corrects a bar in a pruned cache, at the head and partway in, and must hold
/// the results of a hub fed the corrected bars in order.
/// </summary>
/// <remarks>
/// A row marked pending still diverges and is asserted to, so it fails once its
/// hub is fixed; mark it exact then. When no row is pending, remove the flag.
/// </remarks>
[TestClass]
public class PrunedCorrection : TestBase
{
    private const int CacheSize = 150;
    private const int Total = 400;
    private const int LaterBars = 5;

    // name, hub factory, exact (true) or pending (false)
    public static IEnumerable<object[]> Hubs =>
    [
        ["EMA", static (BarHub s) => s.ToEmaHub(14).Results, true],
        ["DEMA", static (BarHub s) => s.ToDemaHub(14).Results, true],
        ["TEMA", static (BarHub s) => s.ToTemaHub(20).Results, true],
        ["TRIX", static (BarHub s) => s.ToTrixHub(14).Results, true],
        ["T3", static (BarHub s) => s.ToT3Hub(5, 0.7).Results, true],
        ["MACD", static (BarHub s) => s.ToMacdHub(12, 26, 9).Results, true],
        ["PVO", static (BarHub s) => s.ToPvoHub(12, 26, 9).Results, true],
        ["PMO", static (BarHub s) => s.ToPmoHub(35, 20, 10).Results, true],
        ["KAMA", static (BarHub s) => s.ToKamaHub(10, 2, 30).Results, true],
        ["ElderRay", static (BarHub s) => s.ToElderRayHub(13).Results, true],
        ["ForceIndex", static (BarHub s) => s.ToForceIndexHub(13).Results, true],
        ["Keltner", static (BarHub s) => s.ToKeltnerHub(20, 2, 10).Results, true],
        ["TSI", static (BarHub s) => s.ToTsiHub(25, 13, 7).Results, true],
        ["STC", static (BarHub s) => s.ToStcHub(10, 23, 50).Results, true],
        ["ChaikinOsc", static (BarHub s) => s.ToChaikinOscHub(3, 10).Results, true],
        ["KVO", static (BarHub s) => s.ToKvoHub(34, 55, 13).Results, true],
        ["Dynamic", static (BarHub s) => s.ToDynamicHub(14, 0.6).Results, true],
        ["Alligator", static (BarHub s) => s.ToAlligatorHub().Results, true],
        ["Gator", static (BarHub s) => s.ToGatorHub().Results, true],
        ["StarcBands", static (BarHub s) => s.ToStarcBandsHub(5, 2, 10).Results, true],
        ["MAMA", static (BarHub s) => s.ToMamaHub(0.5, 0.05).Results, true],
        ["HtTrendline", static (BarHub s) => s.ToHtTrendlineHub().Results, true],
        ["SMI", static (BarHub s) => s.ToSmiHub(13, 25, 2, 9).Results, true],
        ["ATR", static (BarHub s) => s.ToAtrHub(14).Results, false],
        ["AtrStop", static (BarHub s) => s.ToAtrStopHub(21, 3).Results, false],
        ["ADX", static (BarHub s) => s.ToAdxHub(14).Results, false],
        ["RSI", static (BarHub s) => s.ToRsiHub(14).Results, false],
        ["SMMA", static (BarHub s) => s.ToSmmaHub(14).Results, false],
        ["CMO", static (BarHub s) => s.ToCmoHub(14).Results, false],
        ["MFI", static (BarHub s) => s.ToMfiHub(14).Results, false],
        ["StochRsi", static (BarHub s) => s.ToStochRsiHub(14, 14, 3, 1).Results, false],
        ["ConnorsRsi", static (BarHub s) => s.ToConnorsRsiHub(3, 2, 100).Results, false],
        ["SuperTrend", static (BarHub s) => s.ToSuperTrendHub(10, 3).Results, false],
        ["Chandelier", static (BarHub s) => s.ToChandelierHub(22, 3).Results, false],
        ["VolatilityStop", static (BarHub s) => s.ToVolatilityStopHub(7, 3).Results, false],
        ["OBV", static (BarHub s) => s.ToObvHub().Results, false],
        ["ADL", static (BarHub s) => s.ToAdlHub().Results, false],
        ["HeikinAshi", static (BarHub s) => s.ToHeikinAshiHub().Results, false],
        ["ParabolicSar", static (BarHub s) => s.ToParabolicSarHub(0.02, 0.2).Results, false],
        ["FisherTransform", static (BarHub s) => s.ToFisherTransformHub(10).Results, false],
        ["EPMA", static (BarHub s) => s.ToEpmaHub(10).Results, false],
        ["Slope", static (BarHub s) => s.ToSlopeHub(14).Results, false],
        ["PivotPoints", static (BarHub s) => s.ToPivotPointsHub().Results, false],
        ["Pivots", static (BarHub s) => s.ToPivotsHub(2, 2, 20).Results, false],
        ["Fractal", static (BarHub s) => s.ToFractalHub(2).Results, false],
        ["SMA", static (BarHub s) => s.ToSmaHub(14).Results, false],
        ["WMA", static (BarHub s) => s.ToWmaHub(14).Results, false],
        ["HMA", static (BarHub s) => s.ToHmaHub(14).Results, false],
        ["ALMA", static (BarHub s) => s.ToAlmaHub(9, 0.85, 6).Results, false],
        ["VWMA", static (BarHub s) => s.ToVwmaHub(14).Results, false],
        ["BollingerBands", static (BarHub s) => s.ToBollingerBandsHub(20, 2).Results, false],
        ["StdDev", static (BarHub s) => s.ToStdDevHub(14).Results, false],
        ["ROC", static (BarHub s) => s.ToRocHub(14).Results, false],
        ["RocWb", static (BarHub s) => s.ToRocWbHub(20, 5, 5).Results, false],
        ["CCI", static (BarHub s) => s.ToCciHub(20).Results, false],
        ["CMF", static (BarHub s) => s.ToCmfHub(20).Results, false],
        ["Chop", static (BarHub s) => s.ToChopHub(14).Results, false],
        ["Donchian", static (BarHub s) => s.ToDonchianHub(20).Results, false],
        ["FCB", static (BarHub s) => s.ToFcbHub(2).Results, false],
        ["Aroon", static (BarHub s) => s.ToAroonHub(25).Results, false],
        ["Hurst", static (BarHub s) => s.ToHurstHub(100).Results, false],
        ["UlcerIndex", static (BarHub s) => s.ToUlcerIndexHub(14).Results, false],
        ["Ultimate", static (BarHub s) => s.ToUltimateHub(7, 14, 28).Results, false],
        ["DPO", static (BarHub s) => s.ToDpoHub(14).Results, false],
        ["SmaAnalysis", static (BarHub s) => s.ToSmaAnalysisHub(14).Results, false],
        ["MaEnvelopes", static (BarHub s) => s.ToMaEnvelopesHub(14, 2.5).Results, false],
        ["BOP", static (BarHub s) => s.ToBopHub(14).Results, false],
        ["Awesome", static (BarHub s) => s.ToAwesomeHub(5, 34).Results, false],
        ["RollingPivots", static (BarHub s) => s.ToRollingPivotsHub(20, 0).Results, false],
        ["Ichimoku", static (BarHub s) => s.ToIchimokuHub(9, 26, 52).Results, false],
        ["TR", static (BarHub s) => s.ToTrHub().Results, false],
        ["VWAP", static (BarHub s) => s.ToVwapHub().Results, true],
        ["Stoch", static (BarHub s) => s.ToStochHub(14, 3, 3).Results, false],
        ["WilliamsR", static (BarHub s) => s.ToWilliamsRHub(14).Results, false],
        ["Vortex", static (BarHub s) => s.ToVortexHub(14).Results, false],
    ];

    [TestMethod]
    [DynamicData(nameof(Hubs))]
    public void HeadCorrection_MatchesInOrderHub(
        string name, Func<BarHub, IReadOnlyList<ISeries>> attach, bool exact)
    {
        ArgumentNullException.ThrowIfNull(attach);
        AssertCorrection(name, attach, exact, cacheOffset: 0);
    }

    [TestMethod]
    [DynamicData(nameof(Hubs))]
    public void MidCacheCorrection_MatchesInOrderHub(
        string name, Func<BarHub, IReadOnlyList<ISeries>> attach, bool exact)
    {
        ArgumentNullException.ThrowIfNull(attach);
        AssertCorrection(name, attach, exact, cacheOffset: 12);
    }

    private static void AssertCorrection(
        string name, Func<BarHub, IReadOnlyList<ISeries>> attach, bool exact, int cacheOffset)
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

        if (exact)
        {
            sameAtCorrection.Should().BeTrue($"{name} must rebuild a pruned correction exactly");
            sameAfterLaterBars.Should().BeTrue($"{name} must keep streaming exactly after the rebuild");
        }
        else if (cacheOffset == 0)
        {
            // pending (#2154): flips to exact once the hub keeps its prune boundary
            sameAtCorrection.Should().BeFalse($"{name} is pending; mark it exact now that it matches");
        }
    }
}
