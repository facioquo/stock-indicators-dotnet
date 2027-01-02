namespace Catalogging;

/// <summary>
/// Holds readings that divide by a measure of movement to null once their window has none.
/// <see cref="CatalogBadBars"/> holds the buffer list and stream hub to the same results.
/// </summary>
[TestClass]
public class CatalogFlatBars : TestBase
{
    // the close holds from index 107 to 307, and the whole bar from 108
    private static readonly Dictionary<string, (int FirstNull, Func<IEnumerable<double?>> Values)> readings = new() {
        ["Bollinger Bands %B"] = (126, static () => FlatBars.ToBollingerBands(20).Select(static r => r.PercentB)),
        ["Bollinger Bands Z-Score"] = (126, static () => FlatBars.ToBollingerBands(20).Select(static r => r.ZScore)),
        ["CCI"] = (127, static () => FlatBars.ToCci(20).Select(static r => r.Cci)),
        ["Correlation"] = (126, static () => FlatBars.ToCorrelation(OtherBars, 20).Select(static r => r.Correlation)),
        ["Correlation, flat second series"] = (126, static () => OtherBars.ToCorrelation(FlatBars, 20).Select(static r => r.Correlation)),
        ["Slope R-Squared"] = (120, static () => FlatBars.ToSlope(14).Select(static r => r.RSquared)),
        ["Standard Deviation Z-Score"] = (120, static () => FlatBars.ToStdDev(14).Select(static r => r.ZScore)),
        ["Stochastic RSI"] = (120, static () => FlatBars.ToStochRsi(14, 14, 3, 1).Select(static r => r.StochRsi))
    };

    public static IEnumerable<object[]> Cases => readings.Keys.Select(static k => new object[] { k });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void Reading_WithOnePriceAcrossWindow_IsNull(string reading)
    {
        (int first, Func<IEnumerable<double?>> values) = readings[reading];
        List<double?> sut = [.. values()];

        sut[first - 1].Should().NotBeNull();
        sut[first..308].Should().OnlyContain(static v => v == null);
        sut[308].Should().NotBeNull();
    }
}
