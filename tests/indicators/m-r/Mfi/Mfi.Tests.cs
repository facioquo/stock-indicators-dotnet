namespace Tests.Indicators;

[TestClass]
public class MfiTests : TestBase
{
    [TestMethod]
    public void Standard()
    {
        List<MfiResult> results = quotes
            .GetMfi(14)
            .ToList();

        // proper quantities
        Assert.HasCount(502, results);
        Assert.HasCount(488, results.Where(static x => x.Mfi != null));

        // sample values
        MfiResult r1 = results[439];
        Assert.AreEqual(69.0622, r1.Mfi.Round(4));

        MfiResult r2 = results[501];
        Assert.AreEqual(39.9494, r2.Mfi.Round(4));
    }

    [TestMethod]
    public void Chainor()
    {
        List<SmaResult> results = quotes
            .GetMfi()
            .GetSma(10)
            .ToList();

        Assert.HasCount(502, results);
        Assert.HasCount(479, results.Where(static x => x.Sma != null));
    }

    [TestMethod]
    public void SmallLookback()
    {
        int lookbackPeriods = 4;

        List<MfiResult> results = quotes
            .GetMfi(lookbackPeriods)
            .ToList();

        // proper quantities
        Assert.HasCount(502, results);
        Assert.HasCount(498, results.Where(static x => x.Mfi != null));

        // sample values
        MfiResult r1 = results[31];
        Assert.AreEqual(100, r1.Mfi.Round(4));

        MfiResult r2 = results[43];
        Assert.AreEqual(0, r2.Mfi.Round(4));
    }

    [TestMethod]
    public void BadData()
    {
        List<MfiResult> r = badQuotes
            .GetMfi(15)
            .ToList();

        Assert.HasCount(502, r);
        Assert.IsEmpty(r.Where(static x => x.Mfi is double v && double.IsNaN(v)));
    }

    [TestMethod]
    public void NoQuotes()
    {
        List<MfiResult> r0 = noquotes
            .GetMfi()
            .ToList();

        Assert.IsEmpty(r0);

        List<MfiResult> r1 = onequote
            .GetMfi()
            .ToList();

        Assert.HasCount(1, r1);
    }

    [TestMethod]
    public void Removed()
    {
        int lookbackPeriods = 14;

        List<MfiResult> results = quotes
            .GetMfi(lookbackPeriods)
            .RemoveWarmupPeriods()
            .ToList();

        // assertions
        Assert.HasCount(502 - 14, results);

        MfiResult last = results.LastOrDefault();
        Assert.AreEqual(39.9494, last.Mfi.Round(4));
    }

    // bad lookback period
    [TestMethod]
    public void Exceptions()
        => Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetMfi(1));

    [TestMethod]
    public void NoMoneyFlow()
    {
        List<MfiResult> results = TestData
            .GetFlatRange(200, 100, 250)
            .GetMfi(14)
            .ToList();

        Assert.IsNotNull(results[213].Mfi);
        Assert.IsEmpty(results.Skip(214).Take(86).Where(static x => x.Mfi != null));
        Assert.IsNotNull(results[300].Mfi);
    }
}
