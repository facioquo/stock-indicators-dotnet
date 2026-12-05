using FacioQuo.Stock.Indicators;

// A year of made-up daily bars, enough for the agent's code to run against.
DateTime start = new(2025, 1, 2, 0, 0, 0, DateTimeKind.Utc);
List<Bar> bars = [.. Enumerable.Range(0, 252).Select(i =>
{
    decimal close = 100m + (decimal)Math.Sin(i / 10d) * 5m + (i * 0.05m);
    return new Bar(start.AddDays(i), close - 0.5m, close + 1m, close - 1m, close, 1_000_000m + (i * 1_000m));
})];

IReadOnlyList<RsiResult> rsi = bars.ToRsi(14);
Console.WriteLine($"RSI(14) on {rsi[^1].Timestamp:yyyy-MM-dd}: {rsi[^1].Rsi:F2}");
