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

    // name, hub factory, exact (true) or pending (false)
    public static IEnumerable<object[]> Hubs =>
    [
        ["EMA", (BarHub s) => s.ToEmaHub(14).Results, true],
        ["DEMA", (BarHub s) => s.ToDemaHub(14).Results, true],
        ["TEMA", (BarHub s) => s.ToTemaHub(20).Results, true],
        ["TRIX", (BarHub s) => s.ToTrixHub(14).Results, true],
        ["T3", (BarHub s) => s.ToT3Hub(5, 0.7).Results, true],
        ["MACD", (BarHub s) => s.ToMacdHub(12, 26, 9).Results, true],
        ["PVO", (BarHub s) => s.ToPvoHub(12, 26, 9).Results, true],
        ["PMO", (BarHub s) => s.ToPmoHub(35, 20, 10).Results, true],
        ["KAMA", (BarHub s) => s.ToKamaHub(10, 2, 30).Results, true],
        ["ElderRay", (BarHub s) => s.ToElderRayHub(13).Results, true],
        ["ForceIndex", (BarHub s) => s.ToForceIndexHub(13).Results, true],
        ["Keltner", (BarHub s) => s.ToKeltnerHub(20, 2, 10).Results, true],
        ["TSI", (BarHub s) => s.ToTsiHub(25, 13, 7).Results, true],
        ["STC", (BarHub s) => s.ToStcHub(10, 23, 50).Results, true],
        ["ChaikinOsc", (BarHub s) => s.ToChaikinOscHub(3, 10).Results, true],
        ["KVO", (BarHub s) => s.ToKvoHub(34, 55, 13).Results, true],
        ["Dynamic", (BarHub s) => s.ToDynamicHub(14, 0.6).Results, true],
        ["Alligator", (BarHub s) => s.ToAlligatorHub().Results, true],
        ["Gator", (BarHub s) => s.ToGatorHub().Results, true],
        ["StarcBands", (BarHub s) => s.ToStarcBandsHub(5, 2, 10).Results, true],
        ["MAMA", (BarHub s) => s.ToMamaHub(0.5, 0.05).Results, true],
        ["HtTrendline", (BarHub s) => s.ToHtTrendlineHub().Results, true],
        ["SMI", (BarHub s) => s.ToSmiHub(13, 25, 2, 9).Results, true],
        ["ATR", (BarHub s) => s.ToAtrHub(14).Results, false],
        ["AtrStop", (BarHub s) => s.ToAtrStopHub(21, 3).Results, false],
        ["ADX", (BarHub s) => s.ToAdxHub(14).Results, false],
        ["RSI", (BarHub s) => s.ToRsiHub(14).Results, false],
        ["SMMA", (BarHub s) => s.ToSmmaHub(14).Results, false],
        ["CMO", (BarHub s) => s.ToCmoHub(14).Results, false],
        ["MFI", (BarHub s) => s.ToMfiHub(14).Results, false],
        ["StochRsi", (BarHub s) => s.ToStochRsiHub(14, 14, 3, 1).Results, false],
        ["ConnorsRsi", (BarHub s) => s.ToConnorsRsiHub(3, 2, 100).Results, false],
        ["SuperTrend", (BarHub s) => s.ToSuperTrendHub(10, 3).Results, false],
        ["Chandelier", (BarHub s) => s.ToChandelierHub(22, 3).Results, false],
        ["VolatilityStop", (BarHub s) => s.ToVolatilityStopHub(7, 3).Results, false],
        ["OBV", (BarHub s) => s.ToObvHub().Results, false],
        ["ADL", (BarHub s) => s.ToAdlHub().Results, false],
        ["HeikinAshi", (BarHub s) => s.ToHeikinAshiHub().Results, false],
        ["ParabolicSar", (BarHub s) => s.ToParabolicSarHub(0.02, 0.2).Results, false],
        ["FisherTransform", (BarHub s) => s.ToFisherTransformHub(10).Results, false],
        ["EPMA", (BarHub s) => s.ToEpmaHub(10).Results, false],
        ["Slope", (BarHub s) => s.ToSlopeHub(14).Results, false],
        ["PivotPoints", (BarHub s) => s.ToPivotPointsHub().Results, false],
        ["Pivots", (BarHub s) => s.ToPivotsHub(2, 2, 20).Results, false],
        ["Fractal", (BarHub s) => s.ToFractalHub(2).Results, false],
        ["SMA", (BarHub s) => s.ToSmaHub(14).Results, false],
        ["WMA", (BarHub s) => s.ToWmaHub(14).Results, false],
        ["HMA", (BarHub s) => s.ToHmaHub(14).Results, false],
        ["ALMA", (BarHub s) => s.ToAlmaHub(9, 0.85, 6).Results, false],
        ["VWMA", (BarHub s) => s.ToVwmaHub(14).Results, false],
        ["BollingerBands", (BarHub s) => s.ToBollingerBandsHub(20, 2).Results, false],
        ["StdDev", (BarHub s) => s.ToStdDevHub(14).Results, false],
        ["ROC", (BarHub s) => s.ToRocHub(14).Results, false],
        ["RocWb", (BarHub s) => s.ToRocWbHub(20, 5, 5).Results, false],
        ["CCI", (BarHub s) => s.ToCciHub(20).Results, false],
        ["CMF", (BarHub s) => s.ToCmfHub(20).Results, false],
        ["Chop", (BarHub s) => s.ToChopHub(14).Results, false],
        ["Donchian", (BarHub s) => s.ToDonchianHub(20).Results, false],
        ["FCB", (BarHub s) => s.ToFcbHub(2).Results, false],
        ["Aroon", (BarHub s) => s.ToAroonHub(25).Results, false],
        ["Hurst", (BarHub s) => s.ToHurstHub(100).Results, false],
        ["UlcerIndex", (BarHub s) => s.ToUlcerIndexHub(14).Results, false],
        ["Ultimate", (BarHub s) => s.ToUltimateHub(7, 14, 28).Results, false],
        ["DPO", (BarHub s) => s.ToDpoHub(14).Results, false],
        ["SmaAnalysis", (BarHub s) => s.ToSmaAnalysisHub(14).Results, false],
        ["MaEnvelopes", (BarHub s) => s.ToMaEnvelopesHub(14, 2.5).Results, false],
        ["BOP", (BarHub s) => s.ToBopHub(14).Results, false],
        ["Awesome", (BarHub s) => s.ToAwesomeHub(5, 34).Results, false],
        ["RollingPivots", (BarHub s) => s.ToRollingPivotsHub(20, 0).Results, false],
        ["Ichimoku", (BarHub s) => s.ToIchimokuHub(9, 26, 52).Results, false],
        ["TR", (BarHub s) => s.ToTrHub().Results, false],
        ["VWAP", (BarHub s) => s.ToVwapHub().Results, true],
        ["Stoch", (BarHub s) => s.ToStochHub(14, 3, 3).Results, false],
        ["WilliamsR", (BarHub s) => s.ToWilliamsRHub(14).Results, false],
        ["Vortex", (BarHub s) => s.ToVortexHub(14).Results, false],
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

        bool same = subject.SequenceEqual(oracle);

        subjectSource.EndTransmission();
        oracleSource.EndTransmission();

        if (exact)
        {
            same.Should().BeTrue($"{name} must rebuild a pruned correction exactly");
        }
        else if (cacheOffset == 0)
        {
            // pending (#2154): flips to exact once the hub keeps its prune boundary
            same.Should().BeFalse($"{name} is pending; mark it exact now that it matches");
        }
    }
}
