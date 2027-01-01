namespace Tests.Indicators;

[TestClass]
public class IchimokuTests : TestBase
{
    [TestMethod]
    public void Standard()
    {
        int tenkanPeriods = 9;
        int kijunPeriods = 26;
        int senkouBPeriods = 52;

        List<IchimokuResult> results = quotes
            .GetIchimoku(tenkanPeriods, kijunPeriods, senkouBPeriods)
            .ToList();

        // proper quantities
        Assert.HasCount(502, results);
        Assert.AreEqual(494, results.Count(static x => x.TenkanSen != null));
        Assert.AreEqual(477, results.Count(static x => x.KijunSen != null));
        Assert.AreEqual(451, results.Count(static x => x.SenkouSpanA != null));
        Assert.AreEqual(425, results.Count(static x => x.SenkouSpanB != null));
        Assert.AreEqual(476, results.Count(static x => x.ChikouSpan != null));

        // sample values
        IchimokuResult r1 = results[51];
        Assert.AreEqual(224.465m, r1.TenkanSen);
        Assert.AreEqual(221.94m, r1.KijunSen);
        Assert.AreEqual(214.8325m, r1.SenkouSpanA);
        Assert.IsNull(r1.SenkouSpanB);
        Assert.AreEqual(226.35m, r1.ChikouSpan);

        IchimokuResult r2 = results[249];
        Assert.AreEqual(257.15m, r2.TenkanSen);
        Assert.AreEqual(253.085m, r2.KijunSen);
        Assert.AreEqual(246.3125m, r2.SenkouSpanA);
        Assert.AreEqual(241.685m, r2.SenkouSpanB);
        Assert.AreEqual(259.21m, r2.ChikouSpan);

        IchimokuResult r3 = results[475];
        Assert.AreEqual(265.575m, r3.TenkanSen);
        Assert.AreEqual(263.965m, r3.KijunSen);
        Assert.AreEqual(274.9475m, r3.SenkouSpanA);
        Assert.AreEqual(274.95m, r3.SenkouSpanB);
        Assert.AreEqual(245.28m, r3.ChikouSpan);

        IchimokuResult r4 = results[501];
        Assert.AreEqual(241.26m, r4.TenkanSen);
        Assert.AreEqual(251.505m, r4.KijunSen);
        Assert.AreEqual(264.77m, r4.SenkouSpanA);
        Assert.AreEqual(269.82m, r4.SenkouSpanB);
        Assert.IsNull(r4.ChikouSpan);
    }

    [TestMethod]
    public void Extended()
    {
        List<IchimokuResult> r = quotes
            .GetIchimoku(3, 13, 40, 0, 0)
            .ToList();

        Assert.HasCount(502, r);
    }

    [TestMethod]
    public void BadData()
    {
        List<IchimokuResult> r = badQuotes
            .GetIchimoku()
            .ToList();

        Assert.HasCount(502, r);
    }

    [TestMethod]
    public void NoQuotes()
    {
        List<IchimokuResult> r0 = noquotes
            .GetIchimoku()
            .ToList();

        Assert.IsEmpty(r0);

        List<IchimokuResult> r1 = onequote
            .GetIchimoku()
            .ToList();

        Assert.HasCount(1, r1);
    }

    [TestMethod]
    public void Condense()
    {
        List<IchimokuResult> r = quotes
            .GetIchimoku()
            .Condense()
            .ToList();

        Assert.HasCount(502, r);
    }

    [TestMethod]
    public void Exceptions()
    {
        // bad signal period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetIchimoku(0));

        // bad short span period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetIchimoku(9, 0, 52));

        // bad long span period
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetIchimoku(9, 26, 26));

        // invalid offsets
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetIchimoku(9, 26, 52, -1));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetIchimoku(9, 26, 52, -1, 12));

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetIchimoku(9, 26, 52, 12, -1));
    }

    [TestMethod]
    public void NegativePrices()
    {
        // shifted below zero
        List<Quote> negative = quotes
            .Select(static q => new Quote {
                Date = q.Date,
                Open = q.Open - 1000,
                High = q.High - 1000,
                Low = q.Low - 1000,
                Close = q.Close - 1000,
                Volume = q.Volume
            })
            .ToList();

        List<decimal?> expected = quotes.GetIchimoku().Select(static x => x.SenkouSpanB - 1000).ToList();
        List<decimal?> actual = negative.GetIchimoku().Select(static x => x.SenkouSpanB).ToList();

        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void LargeSenkouOffset()
    {
        List<IchimokuResult> results = quotes
            .GetIchimoku(3, 13, 40, 40, 13)
            .ToList();

        // starts once the offset Tenkan and Kijun lines both exist
        Assert.IsNull(results[51].SenkouSpanA);
        Assert.IsNotNull(results[52].SenkouSpanA);
    }
}
