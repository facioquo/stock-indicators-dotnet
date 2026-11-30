namespace Utilities;

/// <summary>
/// Bars priced below zero, as spreads and some futures are: every style finds the
/// true highest high, so the Series matches its list and hub.
/// </summary>
[TestClass]
public class NegativeBarsTests : TestBase
{
    private static readonly IReadOnlyList<Bar> negativeBars
        = [.. Bars.Take(200).Select(static b => new Bar(
            b.Timestamp, b.Open - 1000m, b.High - 1000m, b.Low - 1000m, b.Close - 1000m, b.Volume))];

    [TestMethod]
    public void Aroon_NegativeBars_StylesMatchSeries()
    {
        IReadOnlyList<AroonResult> series = negativeBars.ToAroon();

        series.Where(static r => r.AroonUp is not null)
            .Should().OnlyContain(static r => r.AroonUp >= 0 && r.AroonUp <= 100);

        negativeBars.ToAroonList().IsExactly(series);
        Hub(negativeBars, static p => p.ToAroonHub()).IsExactly(series);
    }

    [TestMethod]
    public void Donchian_NegativeBars_StylesMatchSeries()
    {
        IReadOnlyList<DonchianResult> series = negativeBars.ToDonchian();

        series.Where(static r => r.UpperBand is not null)
            .Should().OnlyContain(static r => r.UpperBand < 0);

        negativeBars.ToDonchianList().IsExactly(series);
        Hub(negativeBars, static p => p.ToDonchianHub()).IsExactly(series);
    }

    [TestMethod]
    public void Ichimoku_NegativeBars_StylesMatchSeries()
    {
        IReadOnlyList<IchimokuResult> series = negativeBars.ToIchimoku();

        series.Where(static r => r.TenkanSen is not null)
            .Should().OnlyContain(static r => r.TenkanSen < 0);

        negativeBars.ToIchimokuList().IsExactly(series);
        Hub(negativeBars, static p => p.ToIchimokuHub()).IsExactly(series);
    }

    private static IReadOnlyList<TResult> Hub<TResult>(
        IReadOnlyList<Bar> bars, Func<BarHub, StreamHub<IBar, TResult>> subscribe)
        where TResult : ISeries
    {
        BarHub provider = new();
        StreamHub<IBar, TResult> hub = subscribe(provider);
        provider.Add(bars);
        return hub.Results;
    }
}
