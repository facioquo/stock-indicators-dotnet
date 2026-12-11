---
title: Result utilities
description: Utilities for working with indicator results after calculation and analysis.
---

# Result utilities

Utilities for working with indicator results after calculation and analysis.

## Remove warmup periods

`results.RemoveWarmupPeriods()` trims the initial warmup periods from indicator results. An overload `.RemoveWarmupPeriods(removePeriods)` lets you specify the exact amount.

```csharp
// automatic — uses the indicator's recommended amount
IReadOnlyList<AdxResult> auto =
  bars.ToAdx(14).RemoveWarmupPeriods();

// custom — remove a specific quantity
IReadOnlyList<AdxResult> custom =
  bars.ToAdx(14).RemoveWarmupPeriods(114);
```

For most indicators, the automatic amount is every leading result with no calculated value. Indicators whose values converge gradually, such as EMA and RSI, also remove the periods they need to converge. See [individual indicator pages](/indicators) for each indicator's recommended pruning amount. Common values:

| Indicator | Removed warmup |
| --------- | -------------- |
| SMA(n) | n − 1 periods |
| EMA(n) | n + 100 periods |
| RSI(n) | 10×n periods |
| ADX(n) | 2×n + 100 periods |
| MACD(fast, slow, signal) | slow + signal + 250 periods |

When every result is still warming up, the automatic form returns an empty list.

::: info Limited availability
The parameterless `.RemoveWarmupPeriods()` is available on the indicators whose pages list it. For the others, use the `.RemoveWarmupPeriods(removePeriods)` overload to prune a specific amount.
:::

::: info Series results only
Use warmup removal on complete Series results. Buffer lists and stream hubs drop their oldest results once full, so the first result may already be past the warmup and trimming by position would remove valid values. `.Find()` and `.Condense()` work on a buffer list or `observer.Results` as well.
:::

::: warning 🚩 Auto-pruning is unstable on chained indicators
Without a `removePeriods` value, the utility derives the pruning amount from the first calculated value. With unusual results or chained indicators, this can over-prune. Specify an explicit amount when chaining.

```csharp
// AVOID: auto-pruning on chained indicators may remove too much
bars.ToEma(20).ToRsi(14).RemoveWarmupPeriods();

// BETTER: predictable, explicit amount
bars.ToEma(20).ToRsi(14).RemoveWarmupPeriods(300);
```

:::

## Find by date

`results.Find(lookupDate)` looks up a single indicator result by date, using a binary search over the time-sorted series. It returns the matching result, or the default value (`null` for reference types) when no result has that exact timestamp.

```csharp
IReadOnlyList<SmaResult> results = bars.ToSma(20);

SmaResult? result = results.Find(DateTime.Parse("2024-01-15"));

if (result is not null)
{
  Console.WriteLine($"SMA: {result.Sma}");
}
```

The comparison is exact, so a timestamp with a time component (such as `09:30:00`) will not match a date-only entry.

::: tip Date-only comparison
To match on date only (ignoring time), use LINQ instead:

```csharp
var target = DateTime.Parse("2024-01-15").Date;
var result = results.FirstOrDefault(r => r.Timestamp.Date == target);
```

:::

For range queries or filtering by value, use LINQ `.Where()` rather than repeated `.Find()` calls.

## Condense

`results.Condense()` removes non-essential results so only meaningful records remain. For example, on [candlestick patterns](/indicators/doji) it returns only the dates where a signal occurs. It is a lightweight filter — it does not recalculate the indicator.

```csharp
// only the dates with Marubozu signals
IReadOnlyList<CandleResult> results =
  bars.ToMarubozu().Condense();
```

`.Condense()` removes results where the value is `null` or `NaN`; for candlestick patterns it removes records with no match (`Match.None`). Behavior varies by indicator type:

| Indicator type | Condensed behavior |
| -------------- | ------------------ |
| Candlestick patterns | Returns only pattern matches |
| Signal-based indicators | Returns only signal points |
| Continuous indicators | Removes warmup-period nulls |

::: warning 🚩 Data reduction
Condensed results contain fewer records than the input and may have gaps in the timeline. This is intentional — use it when you only care about specific events or signals, not the continuous time series.
:::

## Write as text

`results.ToStringOut()` writes bars or results as text: a fixed-width table by default, or CSV or JSON when you pass an `OutType`.

```csharp
IReadOnlyList<EmaResult> results = bars.ToEma(20);

string table = results.ToStringOut();             // fixed-width table
string csv = results.ToStringOut(OutType.Csv);    // or results.ToCsv()
string json = results.ToStringOut(OutType.Json);  // or results.ToJson()
```

| Format | Use it to | Values |
| ------ | --------- | ------ |
| Table | read results in a console or debugger | Rounded for display |
| CSV | open results in a spreadsheet or another tool | Full precision |
| JSON | send or store results | Full precision |

### Table

```plaintext
i   Timestamp          Ema
--  ----------  ----------
19  2017-01-31  214.525000
20  2017-02-01  214.575000
21  2017-02-02  214.633571
```

The `i` column is each row's position in the list. To print only some rows, pass `limitQty` for the first rows, `startIndex` and `endIndex` for a range, or a `filter` predicate, optionally followed by `limitQty`. `results.ToConsole()` writes the table to the console and returns it.

```csharp
// the first three rows with an EMA above 250
Console.Write(results.ToStringOut(r => r.Ema > 250, limitQty: 3));
```

The table shows `double` values to six decimal places, `decimal` values to as many places as their column uses, and `Timestamp` only to the date or time parts that vary. To change a format, pass `args`: [.NET format strings](https://learn.microsoft.com/dotnet/standard/base-types/formatting-types) keyed by a type name or a property name, where a property name wins. The format `unset` shows every digit.

```csharp
Dictionary<string, string> args = new()
{
  { "Double", "F2" },  // every double column
  { "Ema", "unset" }   // the Ema column, every digit
};

Console.Write(results.ToStringOut(limitQty: 30, args: args));
```

### CSV and JSON

CSV has the same columns as the table, except that candlestick pattern results leave out their nested `Candle` column. It writes:

- a header row, then one line per result, each ending with `Environment.NewLine`
- values at full precision in the invariant culture, with ISO 8601 dates
- an empty field for `null` and `NaN`, and `Infinity` or `-Infinity` for infinite values
- double quotes around a field with a comma, double quote, or line break

```plaintext
Timestamp,Ema
2017-01-03T00:00:00,
...
2017-01-31T00:00:00,214.52499999999995
2017-02-01T00:00:00,214.57499999999996
```

JSON matches what `IndicatorJsonContext` writes. `IndicatorJsonContext` is a source-generated `System.Text.Json` context for bar lists and every built-in result list, so it also reads JSON back without reflection, including in trimmed and NativeAOT apps.

```csharp
IReadOnlyList<Bar> bars = JsonSerializer.Deserialize(
  json: barsJson,
  jsonTypeInfo: IndicatorJsonContext.Default.IReadOnlyListBar) ?? [];
```

`OutType.Json` throws `NotSupportedException` for a custom result type, or for a list typed as an interface such as `IReadOnlyList<IReusable>`. Serialize a list of a built-in type instead, or use your own `JsonSerializerContext`.

::: info Why some values show extra digits
Indicators calculate in `double`, which stores most decimal values as the nearest binary fraction. The first `ToEma(20)` value above is the average of 20 closing prices, exactly `214.525`, but it is stored as `214.52499999999995`. CSV and JSON write that stored value exactly, so it reads back unchanged, while the table rounds it to `214.525000`. The difference is about 5 × 10⁻¹⁴, far below any price increment.
:::

## Sort results

`results.ToSortedList()` returns the results as an `IReadOnlyList` in ascending `Timestamp` order.

```csharp
// ensure chronological order before returning custom results
return customResults.ToSortedList();
```

::: info When to use: custom indicators only
Built-in indicators return results in the same order as their input bars, so sorted bars give sorted results. Use `.ToSortedList()` in [custom indicators](/guide/customization), or after merging or re-timestamping results. To sort price data, see [Sort bars](/utilities/bars#sort-bars).
:::

## See also

- [Bar utilities](/utilities/bars) — prepare and transform price bars
- [Additional helper utilities](/utilities/helpers) — math and numerical methods for custom indicators
- [Indicator catalog](/utilities/catalog) — discover indicator metadata programmatically
