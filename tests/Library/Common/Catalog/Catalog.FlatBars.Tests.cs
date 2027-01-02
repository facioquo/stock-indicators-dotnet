namespace Catalogging;

/// <summary>
/// Holds readings that divide by a measure of movement to null once their window has none,
/// and bands and averages to the price.
/// <see cref="CatalogBadBars"/> holds the buffer list and stream hub to the same results.
/// </summary>
[TestClass]
public class CatalogFlatBars : TestBase
{
    // the close holds from index 114 to 314, and the whole bar from 115
    private static readonly Dictionary<string, (int FirstNull, Func<IEnumerable<double?>> Values)> readings = new() {
        ["Bollinger Bands %B"] = (133, static () => FlatBars.ToBollingerBands(20).Select(static r => r.PercentB)),
        ["Bollinger Bands Z-Score"] = (133, static () => FlatBars.ToBollingerBands(20).Select(static r => r.ZScore)),
        ["CCI"] = (134, static () => FlatBars.ToCci(20).Select(static r => r.Cci)),
        ["Correlation"] = (133, static () => FlatBars.ToCorrelation(OtherBars, 20).Select(static r => r.Correlation)),
        ["Correlation, flat second series"] = (133, static () => OtherBars.ToCorrelation(FlatBars, 20).Select(static r => r.Correlation)),
        ["Slope R-Squared"] = (127, static () => FlatBars.ToSlope(14).Select(static r => r.RSquared)),
        ["Standard Deviation Z-Score"] = (127, static () => FlatBars.ToStdDev(14).Select(static r => r.ZScore)),
        ["Stochastic RSI"] = (127, static () => FlatBars.ToStochRsi(14, 14, 3, 1).Select(static r => r.StochRsi))
    };

    public static IEnumerable<object[]> Cases => readings.Keys.Select(static k => new object[] { k });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void Reading_WithOnePriceAcrossWindow_IsNull(string reading)
    {
        (int first, Func<IEnumerable<double?>> values) = readings[reading];
        List<double?> sut = [.. values()];

        sut[first - 1].Should().NotBeNull();
        sut[first..315].Should().OnlyContain(static v => v == null);
        sut[315].Should().NotBeNull();
    }

    [TestMethod]
    public void Average_WithOnePriceAcrossWindow_IsThatPrice()
    {
        double price = (double)FlatBars[115].Close;

        IReadOnlyList<BollingerBandsResult> bands = FlatBars.ToBollingerBands(20);
        bands.Take(133..315).Should().OnlyContain(
            r => r.Sma == price && r.UpperBand == price && r.LowerBand == price && r.Width == 0);

        IReadOnlyList<StdDevResult> deviations = FlatBars.ToStdDev(14);
        deviations.Take(127..315).Should().OnlyContain(r => r.Mean == price && r.StdDev == 0);
    }
}
