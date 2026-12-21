using System.Text.Json;
using FacioQuo.Stock.Indicators;

// the stream hub and buffer list snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001, FQSI0002

// Runs every catalog listing and prints one line per outcome. A NativeAOT publish must
// print exactly what the JIT run prints; any difference is behavior trimming removed.
// Lines carry exception types, not messages: NativeAOT may strip resource strings.

List<Bar> bars = [];
DateTime start = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

for (int i = 0; i < 500; i++)
{
    decimal close = 100m + (decimal)Math.Round((10 * Math.Sin(i / 7d)) + (i / 25d), 4);
    bars.Add(new Bar(start.AddDays(i), close - 0.5m, close + 1.25m, close - 1.5m, close, 1000m + ((i % 17) * 50)));
}

IEnumerable<IBar> source = bars;
int failures = 0;

// Must run before any Catalog member: a listing built by hand is never registered, so
// its method resolves only through the resolver's fallback that builds the catalog.
IndicatorListing handBuilt = new() {
    Uiid = "EMA",
    Name = "Exponential Moving Average",
    Category = Category.MovingAverage,
    MethodName = "ToEma",
    LegendTemplate = "EMA([P1])",
    Parameters = [new() { DisplayName = "Lookback Period", ParameterName = "lookbackPeriods", DataType = "Int32", IsRequired = true }],
    Results = [new() { DisplayName = "EMA", DataName = "Ema", DataType = ResultType.Default }]
};

Require("cold-start/EMA", () => handBuilt.WithParamValue("lookbackPeriods", 20).FromSource(source).Execute<object>());

foreach (IndicatorListing listing in Catalog.Get()
    .OrderBy(static l => l.Uiid, StringComparer.Ordinal)
    .ThenBy(static l => l.Style))
{
    bool noOverloads = listing.GetMethodOverloads().Count == 0;

    if (listing.ResultRecordType is null || noOverloads)
    {
        failures++;
    }

    Report(
        $"{listing.Uiid}/{listing.Style}: {listing.ResultRecordType ?? "NO-RESULT-RECORD-TYPE"}{(noOverloads ? " NO-OVERLOADS" : "")}",
        () => listing.Execute<object>(source));
}

// ToStringOut reads property descriptions from XML beside the assembly, which NativeAOT lacks,
// so the line count is compared rather than the text
Console.WriteLine($"ToStringOut/EMA lines {bars.ToEma(20).ToStringOut().Split('\n').Length}");
Console.Write(bars.ToEma(20).TakeLast(3).ToStringOut(OutType.Csv));
Console.WriteLine(bars.ToMarubozu().TakeLast(2).ToStringOut(OutType.Json));

// Builder paths the loop never takes: a second series, and an omitted parameter.
IReadOnlyList<IReusable> closes = bars.Use(CandlePart.Close);
IReadOnlyList<IReusable> opens = bars.Use(CandlePart.Open);

Require("two-series/CORR", () => Catalog.Get("CORR", Style.Series)!
    .FromSource(closes, "sourceA")
    .WithParamValue("sourceB", opens)
    .FromSource(source)
    .Execute<object>());

Require("omitted/ALMA", () => Catalog.Get("ALMA", Style.Series)!
    .WithoutParam("sigma")
    .FromSource(source)
    .Execute<object>());

// Results serialize through generated metadata, so the trimmed binary writes the same JSON
string emaJson = JsonSerializer.Serialize(bars.ToEma(20), IndicatorJsonContext.Default.IReadOnlyListEmaResult);
Console.WriteLine($"json/EMA {emaJson.Length} {emaJson[^60..]}");

// Bars round-trip through generated metadata, without the obsolete Date alias
string barsJson = JsonSerializer.Serialize(bars, IndicatorJsonContext.Default.IReadOnlyListBar);
IReadOnlyList<Bar> parsed = JsonSerializer.Deserialize(barsJson, IndicatorJsonContext.Default.IReadOnlyListBar)!;
bool barsMatch = parsed.SequenceEqual(bars) && !barsJson.Contains("\"Date\"", StringComparison.Ordinal);

if (!barsMatch)
{
    failures++;
}

Console.WriteLine($"json/Bar {barsJson.Length} {(barsMatch ? "ok" : "MISMATCH")}");

// Snapshots write bars and boundaries through generated metadata, so the trimmed binary resumes a chain the same way:
// one snapshot from the bar hub holds the whole chain, which rebuilds on restore
BarHub capturedBars = new(150);
capturedBars.ToSmaHub(20);
capturedBars.ToRsiHub(14);
capturedBars.Add(bars.Take(300).ToList());
byte[] snapshot = capturedBars.CaptureSnapshot();

BarHub resumedBars = new(150);
SmaHub resumedSma = resumedBars.ToSmaHub(20);
RsiHub resumedRsi = resumedBars.ToRsiHub(14);
resumedBars.RestoreSnapshot(snapshot);
resumedBars.Add(bars.Skip(300).ToList());

bool resumed = resumedSma.Results.SequenceEqual(bars.ToSma(20).TakeLast(150))
    && resumedRsi.Results.SequenceEqual(bars.ToRsi(14).TakeLast(150));

if (!resumed)
{
    failures++;
}

Console.WriteLine($"snapshot {snapshot.Length} {(resumed ? "ok" : "MISMATCH")}");

// a buffer list snapshot uses generated code only, so the trimmed binary resumes a list the same way
RsiList capturedList = new(14) { MaxListSize = 150 };
capturedList.Add(bars.Take(300).ToList());
byte[] listSnapshot = capturedList.CaptureSnapshot();

RsiList resumedList = new(14) { MaxListSize = 150 };
resumedList.RestoreSnapshot(listSnapshot);
resumedList.Add(bars.Skip(300).ToList());

bool listResumed = resumedList.SequenceEqual(bars.ToRsi(14).TakeLast(150));

if (!listResumed)
{
    failures++;
}

Console.WriteLine($"list snapshot {listSnapshot.Length} {(listResumed ? "ok" : "MISMATCH")}");

return failures;

// a case that must execute; a regression rejects it under both runtimes, so the diff alone misses it
void Require(string label, Func<IReadOnlyList<object>> run)
{
    if (!Report(label, run))
    {
        failures++;
    }
}

static bool Report(string label, Func<IReadOnlyList<object>> run)
{
    string outcome;
    bool ok = false;

    try
    {
        IReadOnlyList<object> results = run();
        outcome = $"ok {results.Count} {(results.Count > 0 ? results[^1] : null)}";
        ok = true;
    }
    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
    {
        outcome = $"rejected {ex.GetType().Name}";
    }

    Console.WriteLine($"{label} {outcome}");
    return ok;
}
