namespace Tests.Indicators;

[TestClass]
public class FisherTransformTests : TestBase
{
    [TestMethod]
    public void Standard()
    {
        List<FisherTransformResult> results = quotes
            .GetFisherTransform(10)
            .ToList();

        // proper quantities
        Assert.HasCount(502, results);
        Assert.AreEqual(501, results.Count(static x => x.Fisher != 0));

        // sample values
        Assert.AreEqual(0, results[0].Fisher);
        Assert.IsNull(results[0].Trigger);

        Assert.AreEqual(0.3428, Math.Round(results[1].Fisher.Value, 4));
        Assert.AreEqual(0, results[1].Trigger);

        Assert.AreEqual(0.6873, Math.Round(results[2].Fisher.Value, 4));
        Assert.AreEqual(0.3428, Math.Round(results[2].Trigger.Value, 4));

        Assert.AreEqual(1.3324, Math.Round(results[9].Fisher.Value, 4));
        Assert.AreEqual(1.4704, Math.Round(results[9].Trigger.Value, 4));

        Assert.AreEqual(0.9790, Math.Round(results[10].Fisher.Value, 4));
        Assert.AreEqual(1.3324, Math.Round(results[10].Trigger.Value, 4));

        Assert.AreEqual(6.1509, Math.Round(results[35].Fisher.Value, 4));
        Assert.AreEqual(4.7014, Math.Round(results[35].Trigger.Value, 4));

        Assert.AreEqual(5.4455, Math.Round(results[36].Fisher.Value, 4));
        Assert.AreEqual(6.1509, Math.Round(results[36].Trigger.Value, 4));

        Assert.AreEqual(1.0349, Math.Round(results[149].Fisher.Value, 4));
        Assert.AreEqual(0.7351, Math.Round(results[149].Trigger.Value, 4));

        Assert.AreEqual(1.3496, Math.Round(results[249].Fisher.Value, 4));
        Assert.AreEqual(1.4408, Math.Round(results[249].Trigger.Value, 4));

        Assert.AreEqual(-1.2876, Math.Round(results[501].Fisher.Value, 4));
        Assert.AreEqual(-2.0071, Math.Round(results[501].Trigger.Value, 4));
    }

    [TestMethod]
    public void UseTuple()
    {
        List<FisherTransformResult> results = quotes
            .Use(CandlePart.Close)
            .GetFisherTransform(10)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(501, results.Count(static x => x.Fisher != 0));
    }

    [TestMethod]
    public void TupleNaN()
    {
        List<FisherTransformResult> r = tupleNanny
            .GetFisherTransform(6)
            .ToList();

        Assert.HasCount(200, r);
        Assert.IsEmpty(r.Where(static x => x.Fisher is double v && double.IsNaN(v)));
    }

    [TestMethod]
    public void Chainee()
    {
        List<FisherTransformResult> results = quotes
            .GetSma(2)
            .GetFisherTransform(10)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(501, results.Count(static x => x.Fisher != 0));
    }

    [TestMethod]
    public void Chainor()
    {
        List<SmaResult> results = quotes
            .GetFisherTransform(10)
            .GetSma(10)
            .ToList();

        Assert.HasCount(502, results);
        Assert.AreEqual(493, results.Count(static x => x.Sma != null));
    }

    [TestMethod]
    public void BadData()
    {
        List<FisherTransformResult> r = badQuotes
            .GetFisherTransform(9)
            .ToList();

        Assert.HasCount(502, r);
        Assert.IsEmpty(r.Where(static x => x.Fisher is double v && double.IsNaN(v)));
    }

    [TestMethod]
    public void NoQuotes()
    {
        List<FisherTransformResult> r0 = noquotes
            .GetFisherTransform()
            .ToList();

        Assert.IsEmpty(r0);

        List<FisherTransformResult> r1 = onequote
            .GetFisherTransform()
            .ToList();

        Assert.HasCount(1, r1);
    }

    // bad lookback period
    [TestMethod]
    public void Exceptions()
        => Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            static () => quotes.GetFisherTransform(0));

    [TestMethod]
    public void RestartsAfterGap()
    {
        List<FisherTransformResult> results = TestData
            .GetGap(200, 2)
            .GetFisherTransform(10)
            .ToList();

        Assert.IsNotNull(results[199].Fisher);
        Assert.IsNull(results[200].Fisher);
        Assert.IsNotNull(results[^1].Fisher);
        Assert.IsNotNull(results[^1].Trigger);
    }
}
