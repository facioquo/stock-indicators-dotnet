---
title: Result utilities
description: Utilities for working with indicator results after calculation and analysis.
---

# Result utilities

Utilities for working with indicator results after calculation and analysis.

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

## Sort results

`results.ToSortedList()` returns the results as an `IReadOnlyList` in ascending `Timestamp` order.

```csharp
// ensure chronological order before returning custom results
return customResults.ToSortedList();
```

::: info When to use: custom indicators only
Built-in indicators return results in the same order as their input bars, so sorted bars give sorted results. Use `.ToSortedList()` in [custom indicators](/guide/customization), or after merging or re-timestamping results. To sort price data, see [Sort bars](/utilities/bars#sort-bars).
:::

## Print as a table

`results.ToStringOut()` formats bars or results as a fixed-width table that is easy to read in a console or debugger.

```csharp
IReadOnlyList<EmaResult> results = bars.ToEma(20);

Console.Write(results.ToStringOut(startIndex: 19, endIndex: 22));
```

```plaintext
i   Timestamp          Ema
--  ----------  ----------
19  2017-01-31  214.525000
20  2017-02-01  214.575000
21  2017-02-02  214.633571
22  2017-02-03  214.827517
```

The first column, `i`, is each row's position in the list. Choose which rows to include:

| Call | Rows included |
| ---- | ------------- |
| `ToStringOut()` | All rows |
| `ToStringOut(limitQty)` | The first `limitQty` rows |
| `ToStringOut(startIndex, endIndex)` | Rows `startIndex` through `endIndex` |
| `ToStringOut(filter)` | Rows that match `filter` |
| `ToStringOut(filter, limitQty)` | The first `limitQty` rows that match `filter` |

```csharp
// the first three rows with an EMA above 250
Console.Write(results.ToStringOut(r => r.Ema > 250, limitQty: 3));
```

`results.ToConsole()` writes the table to the console. It accepts `args`, a `filter`, or a `filter` followed by `limitQty`.

### Change number and date formats

The table rounds values to keep columns readable. These are the default formats:

| Values | Default format | Example |
| ------ | -------------- | ------- |
| `double`, `float` | Six decimal places (`F6`) | `214.525000` |
| `decimal` | As many decimal places as the column's values use | `212.61` |
| `int`, `long`, `short` | No decimal places (`F0`) | `96708880` |
| `Timestamp` | Only the date and time parts that vary | `2017-01-31` |
| Other dates | Date and time to the second | `2017-01-31 09:30:00` |

To change a format, pass `args`: a dictionary of [.NET format strings](https://learn.microsoft.com/dotnet/standard/base-types/formatting-types) keyed by a type name or a property name. A property name takes precedence over a type name. The special format `unset` writes a value with no format string, so a `double` shows every digit.

```csharp
Dictionary<string, string> args = new()
{
  { "Double", "F2" },  // every double column
  { "Ema", "unset" }   // the Ema column, every digit
};

Console.Write(results.ToStringOut(limitQty: 30, args: args));
```

To write values without rounding, use [CSV](#write-as-csv-or-json).

## Write as CSV or JSON

Pass an `OutType` to `ToStringOut()` to choose the format, or use the `ToCsv()` and `ToJson()` shorthands.

```csharp
IReadOnlyList<EmaResult> results = bars.ToEma(20);

string csv = results.ToCsv();    // same as results.ToStringOut(OutType.Csv)
string json = results.ToJson();  // same as results.ToStringOut(OutType.Json)
```

```plaintext
Timestamp,Ema
2017-01-03T00:00:00,
...
2017-01-31T00:00:00,214.52499999999995
...
2018-12-31T00:00:00,249.35189668034732
```

CSV output has the same columns as the table, with:

- a header row, then one line per result, each ending with `Environment.NewLine`
- every value at full precision, using the invariant culture
- ISO 8601 dates
- an empty field for `null` and `NaN`, and the text `Infinity` or `-Infinity` for infinite values
- double quotes around any field that contains a comma, double quote, or line break

Candlestick pattern results leave out the nested `Candle` column, so each row stays flat.

JSON output matches [serializing with `IndicatorJsonContext`](#serialize-to-json). It works for bars and the built-in result lists. For a custom result type, or a list typed as an interface such as `IReadOnlyList<IReusable>`, it throws `NotSupportedException`.

`OutType.FixedWidth` returns the same table as [`ToStringOut()`](#print-as-a-table).

## Serialize to JSON

`IndicatorJsonContext` is a source-generated `System.Text.Json` context for bar lists and every built-in result list. Use it to read and write JSON without reflection, including in trimmed and NativeAOT apps.

```csharp
IReadOnlyList<Bar> bars = JsonSerializer.Deserialize(
  json: barsJson,
  jsonTypeInfo: IndicatorJsonContext.Default.IReadOnlyListBar) ?? [];

string json = JsonSerializer.Serialize(
  value: bars.ToEma(20),
  jsonTypeInfo: IndicatorJsonContext.Default.IReadOnlyListEmaResult);
```

## See also

- [Bar utilities](/utilities/bars) — prepare and transform price bars
- [Additional helper utilities](/utilities/helpers) — math and numerical methods for custom indicators
- [Indicator catalog](/utilities/catalog) — discover indicator metadata programmatically
