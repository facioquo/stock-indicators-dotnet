using System.Reflection;

namespace Catalogging;

/// <summary>
/// Runs every cataloged indicator over bars that hold one price, and over the same bars in other
/// price units. A result follows the units or ignores them, so any other difference is rounding
/// that the indicator scaled up.
/// </summary>
[TestClass]
public class CatalogPriceScale : TestBase
{
    // these add one fixed price, or count bricks of a fixed size, so they don't scale
    private static readonly string[] unscaled = ["MINUS", "PLUS", "RENKO"];

    public static IEnumerable<object[]> Cases
        => Catalog.Get(Style.Series).Select(static listing => listing.Uiid)
            .Except(unscaled)
            .Select(static uiid => new object[] { uiid });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void Results_InOtherPriceUnits_AreTheSame(string uiid)
    {
        IReadOnlyList<object> expected = Execute(uiid, FlatBars);
        List<string> failures = [];
        PropertyInfo[] properties = [.. expected[0].GetType().GetProperties().Where(static p
            => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) is Type type
            && (type == typeof(double) || type == typeof(decimal) || type == typeof(int)))];

        properties.Should().NotBeEmpty();

        foreach (decimal scale in (decimal[])[0.7m, 3m])
        {
            IReadOnlyList<object> actual = Execute(uiid, [.. FlatBars.Select(b => b with {
                Open = b.Open * scale, High = b.High * scale, Low = b.Low * scale, Close = b.Close * scale
            })]);

            actual.Should().HaveSameCount(expected);

            foreach (PropertyInfo p in properties)
            {
                failures.AddRange(Check(p, (double)scale, expected, actual));
            }
        }

        failures.Should().BeEmpty();
    }

    /// <summary>
    /// Finds the first value from the held price on that differs, once its units are converted.
    /// </summary>
    private static IEnumerable<string> Check(
        PropertyInfo property, double scale, IReadOnlyList<object> expected, IReadOnlyList<object> actual)
    {
        double[] x = Values(property, expected);
        double[] y = Values(property, actual);
        double tolerance = 1e-6 * x.Where(double.IsFinite).Select(Math.Abs).DefaultIfEmpty().Max();

        // price, squared price, or a reading without units, whichever fits most
        double factor = new[] { 0, 1, 2, -1 }
            .Select(power => Math.Pow(scale, power))
            .MinBy(f => Enumerable.Range(0, x.Length).Where(i => double.IsFinite(x[i]) && double.IsFinite(y[i]))
                .Sum(i => Math.Abs((y[i] / f) - x[i])));

        for (int i = 115; i < x.Length; i++)
        {
            if (double.IsNaN(x[i]) != double.IsNaN(y[i]) || Math.Abs((y[i] / factor) - x[i]) > tolerance)
            {
                yield return $"{property.Name}[{i}] is {x[i]}, and {y[i] / factor} at {scale} times the price";
                yield break;
            }
        }
    }

    private static double[] Values(PropertyInfo property, IReadOnlyList<object> results)
        => [.. results.Select(r => property.GetValue(r) is { } v
            ? Convert.ToDouble(v, invariantCulture)
            : double.NaN)];

    private static IReadOnlyList<object> Execute(string uiid, IReadOnlyList<Bar> bars)
    {
        IndicatorListing listing = Catalog.Get(uiid, Style.Series)
            ?? throw new InvalidOperationException($"{uiid} has no series listing.");

        Dictionary<string, object> series = (listing.Parameters ?? [])
            .Where(static p => p.DataType == IndicatorParam.SeriesDataType)
            .ToDictionary(static p => p.ParameterName, _ => (object)bars, StringComparer.Ordinal);

        return ListingExecutor.Execute<object>(bars, listing, series);
    }
}
