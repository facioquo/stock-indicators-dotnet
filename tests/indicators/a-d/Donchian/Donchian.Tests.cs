namespace Tests.Indicators;

[TestClass]
public class DonchianTests : TestBase
{
    [TestMethod]
    public void Standard()
    {
        List<DonchianResult> results = quotes
            .GetDonchian(20)
            .ToList();

        // proper quantities
        Assert.HasCount(502, results);
        Assert.AreEqual(482, results.Count(static x => x.Centerline != null));
        Assert.AreEqual(482, results.Count(static x => x.UpperBand != null));
        Assert.AreEqual(482, results.Count(static x => x.LowerBand != null));
        Assert.AreEqual(482, results.Count(static x => x.Width != null));

        // sample values
        DonchianResult r1 = results[19];
        Assert.IsNull(r1.Centerline);
        Assert.IsNull(r1.UpperBand);
        Assert.IsNull(r1.LowerBand);
        Assert.IsNull(r1.Width);

        DonchianResult r2 = results[20];
        Assert.AreEqual(214.2700m, r2.Centerline.Round(4));
        Assert.AreEqual(217.0200m, r2.UpperBand.Round(4));
        Assert.AreEqual(211.5200m, r2.LowerBand.Round(4));
        Assert.AreEqual(0.025669m, r2.Width.Round(6));

        DonchianResult r3 = results[249];
        Assert.AreEqual(254.2850m, r3.Centerline.Round(4));
        Assert.AreEqual(258.7000m, r3.UpperBand.Round(4));
        Assert.AreEqual(249.8700m, r3.LowerBand.Round(4));
        Assert.AreEqual(0.034725m, r3.Width.Round(6));

        DonchianResult r4 = results[485];
        Assert.AreEqual(265.5350m, r4.Centerline.Round(4));
        Assert.AreEqual(274.3900m, r4.UpperBand.Round(4));
        Assert.AreEqual(256.6800m, r4.LowerBand.Round(4));
        Assert.AreEqual(0.066696m, r4.Width.Round(6));

        DonchianResult r5 = results[501];
        Assert.AreEqual(251.5050m, r5.Centerline.Round(4));
        Assert.AreEqual(273.5900m, r5.UpperBand.Round(4));
        Assert.AreEqual(229.4200m, r5.LowerBand.Round(4));
        Assert.AreEqual(0.175623m, r5.Width.Round(6));
    }

    [TestMethod]
    public void BadData()
    {
        List<DonchianResult> r = badQuotes
            .GetDonchian(15)
            .ToList();

        Assert.HasCount(502, r);
    }

    [TestMethod]
    public void NoQuotes()
    {
        List<DonchianResult> r0 = noquotes
            .GetDonchian()
            .ToList();

        Assert.IsEmpty(r0);

        List<DonchianResult> r1 = onequote
            .GetDonchian()
            .ToList();

        Assert.HasCount(1, r1);
    }

    [TestMethod]
    public void Condense()
    {
        List<DonchianResult> r = quotes
            .GetDonchian(20)
            .Condense()
            .ToList();

        // assertions
        Assert.HasCount(502 - 20, r);

        DonchianResult last = r.LastOrDefault();
        Assert.AreEqual(251.5050m, last.Centerline.Round(4));
        Assert.AreEqual(273.5900m, last.UpperBand.Round(4));
        Assert.AreEqual(229.4200m, last.LowerBand.Round(4));
        Assert.AreEqual(0.175623m, last.Width.Round(6));
    }

    [TestMethod]
    public void Removed()
    {
        List<DonchianResult> results = quotes
            .GetDonchian(20)
            .RemoveWarmupPeriods()
            .ToList();

        // assertions
        Assert.HasCount(502 - 20, results);

        DonchianResult last = results.LastOrDefault();
        Assert.AreEqual(251.5050m, last.Centerline.Round(4));
        Assert.AreEqual(273.5900m, last.UpperBand.Round(4));
        Assert.AreEqual(229.4200m, last.LowerBand.Round(4));
        Assert.AreEqual(0.175623m, last.Width.Round(6));
    }

    // bad lookback period
    [TestMethod]
    public void Exceptions()
        => Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetDonchian(0));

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

        List<decimal?> expected = quotes.GetDonchian(20).Select(static x => x.UpperBand - 1000).ToList();
        List<decimal?> actual = negative.GetDonchian(20).Select(static x => x.UpperBand).ToList();

        CollectionAssert.AreEqual(expected, actual);
    }
}
