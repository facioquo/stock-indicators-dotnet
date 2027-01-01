namespace Tests.Indicators;

[TestClass]
public class HurstTests : TestBase
{
    [TestMethod]
    public void StandardLong()
    {
        List<HurstResult> results = longestQuotes
            .GetHurst(longestQuotes.Count() - 1)
            .ToList();

        // assertions

        // proper quantities
        Assert.HasCount(15821, results);
        Assert.ContainsSingle(static x => x.HurstExponent != null, results);

        // sample value
        HurstResult r15820 = results[15820];
        Assert.AreEqual(0.479755, r15820.HurstExponent.Round(6));
        Assert.AreEqual(0.471156, r15820.HurstExponentAL.Round(6));
    }

    [TestMethod]
    public void StirlingBoundary()
    {
        // lookbackPeriods=500 produces chunk sizes [500, 250, 125, 62, 31, 15]
        // which straddle the n=340 Stirling/exact-gamma branch boundary.
        // First chunk uses the Stirling Variant A path; the rest use the
        // exact LogGamma path.
        List<HurstResult> results = quotes
            .GetHurst(500)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(2, results.Count(static x => x.HurstExponent != null));
        Assert.AreEqual(2, results.Count(static x => x.HurstExponentAL != null));

        HurstResult last = results[501];
        Assert.AreEqual(0.568000, last.HurstExponent.Round(6));
        Assert.AreEqual(0.516229, last.HurstExponentAL.Round(6));
    }

    [TestMethod]
    public void UseTuple()
    {
        List<HurstResult> results = quotes
            .Use(CandlePart.Close)
            .GetHurst(100)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(402, results.Count(static x => x.HurstExponent != null));
        Assert.AreEqual(402, results.Count(static x => x.HurstExponentAL != null));

        // sample value: last result
        HurstResult last = results[501];
        Assert.AreEqual(0.564643, last.HurstExponent.Round(6));
        Assert.AreEqual(0.497004, last.HurstExponentAL.Round(6));
    }

    [TestMethod]
    public void TupleNaN()
    {
        List<HurstResult> r = tupleNanny
            .GetHurst(100)
            .ToList();

        Assert.HasCount(200, r);
        Assert.IsEmpty(r.Where(static x => x.HurstExponent is double v && double.IsNaN(v)));
        Assert.IsEmpty(r.Where(static x => x.HurstExponentAL is double v && double.IsNaN(v)));
    }

    [TestMethod]
    public void Chainor()
    {
        List<SmaResult> results = quotes
            .GetHurst(100)
            .GetSma(10)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(393, results.Count(static x => x.Sma != null));
    }

    [TestMethod]
    public void Chainee()
    {
        List<HurstResult> results = quotes
            .GetSma(10)
            .GetHurst(100)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(393, results.Count(static x => x.HurstExponent != null));
    }

    [TestMethod]
    public void BadData()
    {
        List<HurstResult> r = badQuotes
            .GetHurst(150)
            .ToList();

        Assert.HasCount(502, r);
        Assert.IsEmpty(r.Where(static x => x.HurstExponent is double v && double.IsNaN(v)));
        Assert.IsEmpty(r.Where(static x => x.HurstExponentAL is double v && double.IsNaN(v)));
    }

    [TestMethod]
    public void NoQuotes()
    {
        List<HurstResult> r0 = noquotes
            .GetHurst()
            .ToList();

        Assert.IsEmpty(r0);

        List<HurstResult> r1 = onequote
            .GetHurst()
            .ToList();

        Assert.HasCount(1, r1);
    }

    [TestMethod]
    public void Removed()
    {
        List<HurstResult> results = longestQuotes.GetHurst(longestQuotes.Count() - 1)
            .RemoveWarmupPeriods()
            .ToList();

        // assertions
        Assert.HasCount(1, results);

        HurstResult last = results.LastOrDefault();
        Assert.AreEqual(0.479755, last.HurstExponent.Round(6));
        Assert.AreEqual(0.471156, last.HurstExponentAL.Round(6));
    }

    // bad lookback period
    [TestMethod]
    public void Exceptions()
        => Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetHurst(19));

    [TestMethod]
    public void NoVariance()
    {
        List<HurstResult> results = TestData
            .GetFlatRange(0, 502, 100)
            .GetHurst(100)
            .ToList();

        Assert.HasCount(502, results);
        Assert.IsEmpty(results.Where(static x => x.HurstExponent != null));
        Assert.IsEmpty(results.Where(static x => x.HurstExponentAL != null));
    }
}
