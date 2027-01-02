using System.Reflection;

namespace Catalogging;

/// <summary>
/// Runs every cataloged indicator, in every style, over the bad bar sets. An incalculable
/// period is null, so no result property holds NaN or Infinity; only the chainable
/// <see cref="IReusable.Value"/> may show NaN. The buffer list and stream hub equal Series.
/// </summary>
[TestClass]
public class CatalogBadBars : TestBase
{
    // leading zeros, a zero where the default ATR warmup ends, and later gaps
    private static readonly int[] zeroes = [0, 1, 2, 14, 61, 62, 63, 200];

    private static readonly Dictionary<string, IReadOnlyList<Bar>> sets = new() {
        // redated, because a bar hub merges the rows that have no date
        ["bad"] = [.. BadBars.Select(static (b, i) => b with { Timestamp = Bars[i].Timestamp })],
        ["zeroes"] = ZeroesBars,
        ["big"] = BigBars,
        ["gaps"] = [.. Bars.Select(static (b, i) => zeroes.Contains(i)
            ? b with { Open = 0, High = 0, Low = 0, Close = 0, Volume = 0 }
            : b)],
        // no movement at the start, and again long enough to fill any default window
        ["flat"] = [.. Bars.Select(static (b, i) => i is < 100 or (>= 200 and < 400)
            ? b with { Open = 100, High = 100, Low = 100, Close = 100 }
            : b)],
        ["held"] = FlatBars,
        ["rise"] = [.. Bars.Select(static (b, i) => b with {
            Open = 100 + i, High = 101 + i, Low = 99 + i, Close = 100 + i
        })]
    };

    public static IEnumerable<object[]> Cases
        => sets.Keys.SelectMany(static set => Catalog.Get(Style.Series)
            .Select(listing => new object[] { set, listing.Uiid }))
            // prices this large make too many bricks at the default brick size
            .Where(static c => c is not ["bad" or "big", "RENKO"]);

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void AllStyles_WithBadBars_HaveNullWhenIncalculable(string set, string uiid)
    {
        IReadOnlyList<Bar> bars = sets[set];
        List<string> failures = [];
        IReadOnlyList<object> expected = [];

        foreach (Style style in (Style[])[Style.Series, Style.Buffer, Style.Stream])
        {
            IndicatorListing? listing = Catalog.Get(uiid, style);

            if (listing is null)
            {
                continue;
            }

            IReadOnlyList<object> actual = ListingExecutor.Execute<object>(bars, listing, SeriesArgs(listing, bars));

            if (style == Style.Series)
            {
                expected = actual;
            }

            failures.AddRange(Check(style, expected, actual));
        }

        failures.Should().BeEmpty();
    }

    /// <summary>
    /// Finds the first bad value, or difference from Series, in each result property.
    /// </summary>
    private static IEnumerable<string> Check(
        Style style, IReadOnlyList<object> expected, IReadOnlyList<object> actual)
    {
        if (actual.Count != expected.Count)
        {
            yield return $"{style}: {actual.Count} results, Series has {expected.Count}";
            yield break;
        }

        if (actual.Count == 0)
        {
            yield break;
        }

        foreach (PropertyInfo p in actual[0].GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            for (int i = 0; i < actual.Count; i++)
            {
                object? value = p.GetValue(actual[i]);
                bool isBad = value is double v
                    && (double.IsInfinity(v) || (double.IsNaN(v) && p.Name != nameof(IReusable.Value)));

                if (isBad || !Equals(value, p.GetValue(expected[i])))
                {
                    yield return $"{style}: {p.Name}[{i}] is {value}, Series has {p.GetValue(expected[i])}";
                    break;
                }
            }
        }
    }

    private static Dictionary<string, object> SeriesArgs(IndicatorListing listing, IReadOnlyList<Bar> bars)
        => (listing.Parameters ?? [])
            .Where(static p => p.DataType == IndicatorParam.SeriesDataType)
            .ToDictionary(static p => p.ParameterName, _ => (object)bars, StringComparer.Ordinal);
}
