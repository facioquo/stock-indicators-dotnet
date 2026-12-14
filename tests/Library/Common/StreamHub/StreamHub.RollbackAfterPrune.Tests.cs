namespace Observables;

/// <summary>
/// A rollback that reaches the head of a pruned cache rebuilds the same results
/// as a hub fed every bar in order, for one hub of each stateful kind:
/// recursive (EMA), Wilder (ATR, ADX), cumulative (OBV), and window (SMA).
/// </summary>
/// <remarks>
/// <c>StreamHub.PrunedCorrection</c> covers every stream hub the same way.
/// </remarks>
[TestClass]
public class RollbackAfterPrune : TestBase
{
    private const int Total = 120;
    private const int SmallCache = 30; // >= each warmup, but << Total so the head prunes

    /// <summary>
    /// Builds subject (stream all, then correct the earliest cached bar) and a
    /// fresh oracle (corrected sequence in order), then counts result mismatches.
    /// </summary>
    private static int CountMismatches<T>(
        int cacheSize,
        Func<BarHub, IReadOnlyList<T>> attach,
        Func<T, double?> selector)
        where T : ISeries
    {
        IReadOnlyList<Bar> originals = Bars.Take(Total).ToList();

        BarHub subjectSource = new(maxCacheSize: cacheSize);
        IReadOnlyList<T> subject = attach(subjectSource);
        subjectSource.Add(originals);

        // correct the earliest still-cached bar (== earliest overall when no prune)
        Bar head = (Bar)subjectSource.Bars[0];
        int headIndex = 0;
        for (int j = 0; j < originals.Count; j++)
        {
            if (originals[j].Timestamp == head.Timestamp)
            {
                headIndex = j;
                break;
            }
        }

        Bar corrected = head with {
            Open = head.Open * 1.05m,
            High = head.High * 1.05m,
            Low = head.Low * 1.05m,
            Close = head.Close * 1.05m
        };
        subjectSource.Add(corrected);

        List<Bar> correctedSequence = [.. originals];
        correctedSequence[headIndex] = corrected;
        BarHub oracleSource = new(maxCacheSize: cacheSize);
        IReadOnlyList<T> oracle = attach(oracleSource);
        oracleSource.Add(correctedSequence);

        int mismatches = 0;
        int n = Math.Min(subject.Count, oracle.Count);
        for (int k = 0; k < n; k++)
        {
            if (selector(subject[k]) != selector(oracle[k]))
            {
                mismatches++;
            }
        }

        subjectSource.EndTransmission();
        oracleSource.EndTransmission();
        return mismatches;
    }

    [TestMethod]
    public void AdequateCache_HeadCorrection_MatchesOracleExactly()
    {
        // with no prune, a correction at the very first bar rebuilds exactly
        int mismatches = CountMismatches(
            cacheSize: 100_000,
            attach: static source => source.ToAtrHub(14).Results,
            selector: static r => r.Atr);

        mismatches.Should().Be(0,
            "with the full history retained, a head correction re-seeds from the true warmup");
    }

    [TestMethod]
    public void SmallCachePrune_HeadCorrection_MatchesOracleExactly()
    {
        CountMismatches(SmallCache, static s => s.ToEmaHub(14).Results, static r => r.Ema)
            .Should().Be(0, "EMA keeps the state before its cache head");

        CountMismatches(SmallCache, static s => s.ToAtrHub(14).Results, static r => r.Atr)
            .Should().Be(0, "Wilder ATR keeps the state before its cache head");

        CountMismatches(SmallCache, static s => s.ToAdxHub(14).Results, static r => r.Adx)
            .Should().Be(0, "Wilder ADX keeps the state before its cache head");

        CountMismatches(SmallCache, static s => s.ToObvHub().Results, static r => r.Obv)
            .Should().Be(0, "cumulative OBV keeps its running total before its cache head");

        // the retained cache no longer spans a full lookback at its head
        CountMismatches(SmallCache, static s => s.ToSmaHub(14).Results, static r => r.Sma)
            .Should().Be(0, "SMA reads the pruned bars its window still needs");
    }
}
