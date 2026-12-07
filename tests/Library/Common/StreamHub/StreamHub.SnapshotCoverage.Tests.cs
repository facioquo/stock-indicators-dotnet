// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

/// <summary>
/// Every stream hub, restored from a chain snapshot's bytes, matches a chain that never stopped:
/// right after the restore, through corrections at the newest bar, partway into the cache and at
/// the cache head, and as more bars arrive, pruned or not.
/// </summary>
/// <remarks>
/// The rows are the prune harness's, in <see cref="PrunedCorrection.Hubs"/>, so a new stream hub
/// joins both. A hub without snapshot support yet is listed in <see cref="Unsupported"/>.
/// </remarks>
[TestClass]
public class SnapshotCoverage : TestBase
{
    private const int CacheSize = 150;
    private const int Total = 400;
    private const int LaterBars = 5;

    // hubs that cannot be captured yet; a supported hub listed here fails
    private static readonly HashSet<string> Unsupported = [
        "DEMA", "TEMA", "TRIX", "T3", "KAMA", "Dynamic", "HtTrendline", "SMMA",
        "WMA", "HMA", "ALMA", "VWMA",
        "ATR", "ADL", "OBV", "MACD", "ElderRay", "ForceIndex", "ChaikinOsc", "Alligator", "Gator", "Keltner",
        "AtrStop", "Chandelier", "FisherTransform", "PivotPoints", "PMO", "PVO", "RocWb", "SMI",
        "StarcBands", "TSI", "VolatilityStop", "ConnorsRsi", "Renko", "MAMA", "VWAP",
        "StochRsi", "EPMA", "STC", "MaEnvelopes",
        "PairMath", "Beta", "Correlation", "PRS"];

    [TestMethod]
    [DynamicData(nameof(PrunedCorrection.Hubs), typeof(PrunedCorrection))]
    public void Restore_Pruned_MatchesAnUninterruptedChain(string name, Func<BarHub, IReadOnlyList<ISeries>> attach)
        => AssertRestore(name, attach, CacheSize);

    [TestMethod]
    [DynamicData(nameof(PrunedCorrection.Hubs), typeof(PrunedCorrection))]
    public void Restore_Unpruned_MatchesAnUninterruptedChain(string name, Func<BarHub, IReadOnlyList<ISeries>> attach)
        => AssertRestore(name, attach, null);

    private static void AssertRestore(string name, Func<BarHub, IReadOnlyList<ISeries>> attach, int? cacheSize)
    {
        ArgumentNullException.ThrowIfNull(attach);

        List<Bar> bars = [.. Bars.Take(Total + LaterBars)];
        int split = cacheSize is null ? 300 : Total;

        BarHub uninterruptedBars = new(cacheSize);
        IReadOnlyList<ISeries> uninterrupted = attach(uninterruptedBars);
        uninterruptedBars.Add(bars.Take(split).ToList());

        if (Unsupported.Contains(name))
        {
            uninterruptedBars.SupportsSnapshots.Should().BeFalse($"{name} is listed as unsupported");
            return;
        }

        uninterruptedBars.SupportsSnapshots.Should().BeTrue(name);

        BarHub restoredBars = new(cacheSize);
        IReadOnlyList<ISeries> restored = attach(restoredBars);
        restoredBars.RestoreSnapshot(uninterruptedBars.CaptureSnapshot());

        AssertSame("after restore");

        int count = uninterruptedBars.Cache.Count;
        foreach ((string label, int index) in new[] { ("newest", count - 1), ("middle", count / 2), ("head", 0) })
        {
            Bar target = (Bar)uninterruptedBars.Cache[index];
            Bar revised = target with {
                High = target.High * 1.02m,
                Close = target.Close * 1.01m,
                Volume = target.Volume * 1.1m
            };

            uninterruptedBars.Add(revised);
            restoredBars.Add(revised);
            AssertSame($"{label} correction");
        }

        uninterruptedBars.Add(bars.Skip(split).ToList());
        restoredBars.Add(bars.Skip(split).ToList());

        AssertSame("after more bars");
        restoredBars.CaptureSnapshot().Should().Equal(uninterruptedBars.CaptureSnapshot(), name);

        void AssertSame(string when)
            => restored.SequenceEqual(uninterrupted).Should().BeTrue($"{name} must match {when}");
    }
}
