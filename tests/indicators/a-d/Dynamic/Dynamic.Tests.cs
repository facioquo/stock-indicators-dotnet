namespace Tests.Indicators;

[TestClass]
public class McGinleyDynamicTests : TestBase
{
    [TestMethod]
    public void Standard()
    {
        List<DynamicResult> results = quotes
            .GetDynamic(14)
            .ToList();

        // assertions
        Assert.HasCount(502, results);
        Assert.HasCount(501, results.Where(static x => x.Dynamic != null));

        // sample values
        DynamicResult r1 = results[1];
        Assert.AreEqual(212.9465, r1.Dynamic.Round(4));

        DynamicResult r25 = results[25];
        Assert.AreEqual(215.4801, r25.Dynamic.Round(4));

        DynamicResult r250 = results[250];
        Assert.AreEqual(256.0554, r250.Dynamic.Round(4));

        DynamicResult r501 = results[501];
        Assert.AreEqual(245.7356, r501.Dynamic.Round(4));
    }

    [TestMethod]
    public void UseTuple()
    {
        List<DynamicResult> results = quotes
            .Use(CandlePart.Close)
            .GetDynamic(20)
            .ToList();

        Assert.HasCount(502, results);
        Assert.HasCount(501, results.Where(static x => x.Dynamic != null));
        Assert.IsEmpty(results.Where(static x => x.Dynamic is double v && double.IsNaN(v)));
    }

    [TestMethod]
    public void TupleNaN()
    {
        List<DynamicResult> r = tupleNanny
            .GetDynamic(6)
            .ToList();

        Assert.HasCount(200, r);
        Assert.IsEmpty(r.Where(static x => x.Dynamic is double v && double.IsNaN(v)));
    }

    [TestMethod]
    public void Chainee()
    {
        List<DynamicResult> results = quotes
            .GetSma(10)
            .GetDynamic(14)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(492, results.Count(static x => x.Dynamic != null));
    }

    [TestMethod]
    public void Chainor()
    {
        List<SmaResult> results = quotes
            .GetDynamic(14)
            .GetSma(10)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(492, results.Count(static x => x.Sma != null));
    }

    [TestMethod]
    public void BadData()
    {
        List<DynamicResult> r = badQuotes
            .GetDynamic(15)
            .ToList();

        Assert.HasCount(502, r);
        Assert.IsEmpty(r.Where(static x => x.Dynamic is double v && double.IsNaN(v)));
    }

    [TestMethod]
    public void NoQuotes()
    {
        List<DynamicResult> r0 = noquotes
            .GetDynamic(14)
            .ToList();

        Assert.IsEmpty(r0);

        List<DynamicResult> r1 = onequote
            .GetDynamic(14)
            .ToList();

        Assert.HasCount(1, r1);
    }

    [TestMethod]
    public void Exceptions()
    {
        // bad lookback period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetDynamic(0));

        // bad k-factor
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetDynamic(14, 0));
    }

    [TestMethod]
    public void ZeroPrior()
    {
        List<DynamicResult> results = TestData
            .GetFlatRange(200, 10, 0)
            .GetDynamic(14)
            .ToList();

        Assert.IsEmpty(results.Where(static x => x.Dynamic is double v && (double.IsNaN(v) || double.IsInfinity(v))));
        Assert.IsNotNull(results[199].Dynamic);
        Assert.IsNull(results[205].Dynamic);
        Assert.IsNotNull(results[^1].Dynamic);
    }

    [TestMethod]
    public void RestartsAfterGap()
    {
        List<DynamicResult> results = TestData
            .GetGap(200, 2)
            .GetDynamic(14)
            .ToList();

        Assert.IsNull(results[201].Dynamic);
        Assert.IsNull(results[202].Dynamic);
        Assert.IsNotNull(results[203].Dynamic);
    }
}
