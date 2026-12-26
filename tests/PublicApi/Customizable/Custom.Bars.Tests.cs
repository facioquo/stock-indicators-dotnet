using Sut;

namespace Customization;

// CUSTOM BARS

[TestClass, TestCategory("Integration")]
public class CustomBars : TestBaseWithPrecision
{
    private static readonly IReadOnlyList<Bar> bars = Data.GetDefault();
    private static readonly IReadOnlyList<Bar> intraday = Data.GetIntraday();

    [TestMethod]
    public void CustomBarSeries()
    {
        List<CustomBar> myGenericHistory = bars
            .Select(static x => new CustomBar {
                CloseDate = x.Timestamp,
                Open = x.Open,
                High = x.High,
                Low = x.Low,
                CloseValue = x.Close,
                Volume = x.Volume,
                MyOtherProperty = 123456
            })
            .ToList();

        IReadOnlyList<EmaResult> results = myGenericHistory.ToEma(20);

        // proper quantities
        Assert.HasCount(502, results);
        Assert.HasCount(483, results.Where(static x => x.Ema != null));

        // sample values
        EmaResult r1 = results[501];
        r1.Ema.Should().BeApproximately(249.3519, Money4);

        EmaResult r2 = results[249];
        r2.Ema.Should().BeApproximately(255.3873, Money4);

        EmaResult r3 = results[29];
        r3.Ema.Should().BeApproximately(216.6228, Money4);
    }

    [TestMethod]
    public void CustomBarEquality()
    {
        CustomBar q1 = new() {
            CloseDate = EvalDate,
            Open = 1m,
            High = 1m,
            Low = 1m,
            CloseValue = 1m,
            Volume = 100
        };

        CustomBar q2 = new() {
            CloseDate = EvalDate,
            Open = 1m,
            High = 1m,
            Low = 1m,
            CloseValue = 1m,
            Volume = 100
        };

        CustomBar q3 = new() {
            CloseDate = EvalDate,
            Open = 1m,
            High = 1m,
            Low = 1m,
            CloseValue = 2m,
            Volume = 99
        };

        Assert.IsTrue(Equals(q1, q2));
        Assert.IsFalse(Equals(q1, q3));

        Assert.IsTrue(q1.Equals(q2));
        Assert.IsFalse(q1.Equals(q3));

        Assert.IsTrue(q1 == q2, "== operator");
        Assert.IsFalse(q1 == q3, "== operator");

        Assert.IsFalse(q1 != q2, "!= operator");
        Assert.IsTrue(q1 != q3, "!= operator");
    }

    [TestMethod]
    public void CustomBarAggregate()
    {
        List<CustomBar> myGenericHistory = intraday
            .Select(static x => new CustomBar {
                CloseDate = x.Timestamp,
                Open = x.Open,
                High = x.High,
                Low = x.Low,
                CloseValue = x.Close,
                Volume = x.Volume,
                MyOtherProperty = 123456
            })
            .ToList();

        IReadOnlyList<Bar> barsList = myGenericHistory
            .Aggregate(BarInterval.TwoHours);

        // proper quantities
        Assert.HasCount(20, barsList);

        // sample values
        Bar r19 = barsList[19];
        Assert.AreEqual(369.04m, r19.Low);
    }

    [TestMethod]
    public void CustomBarAggregateTimeSpan()
    {
        List<CustomBar> myGenericHistory = intraday
            .Select(static x => new CustomBar {
                CloseDate = x.Timestamp,
                Open = x.Open,
                High = x.High,
                Low = x.Low,
                CloseValue = x.Close,
                Volume = x.Volume,
                MyOtherProperty = 123456
            })
            .ToList();

        IReadOnlyList<Bar> barsList = myGenericHistory
            .Aggregate(TimeSpan.FromHours(2));

        // proper quantities
        Assert.HasCount(20, barsList);

        // sample values
        Bar r19 = barsList[19];
        Assert.AreEqual(369.04m, r19.Low);
    }

    [TestMethod]
    public void CustomBarInheritedSeries()
    {
        List<CustomBarInherited> myGenericHistory = bars
            .Select(static x => new CustomBarInherited(
                CloseDate: x.Timestamp,
                Open: x.Open,
                High: x.High,
                Low: x.Low,
                Close: x.Close,
                Volume: x.Volume,
                MyOtherProperty: 123456))
            .ToList();

        IReadOnlyList<EmaResult> results = myGenericHistory.ToEma(20);

        // proper quantities
        Assert.HasCount(502, results);
        Assert.HasCount(483, results.Where(static x => x.Ema != null));

        // sample values
        EmaResult r1 = results[501];
        r1.Ema.Should().BeApproximately(249.3519, Money4);

        EmaResult r2 = results[249];
        r2.Ema.Should().BeApproximately(255.3873, Money4);

        EmaResult r3 = results[29];
        r3.Ema.Should().BeApproximately(216.6228, Money4);
    }
}
