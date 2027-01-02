---
title: Average Directional Index (ADX)
description: Created by J. Welles Wilder, the Average Directional Index (ADX) is part of the Directional Movement system (commonly referred to as DMI). This system includes the Positive and Negative Directional Indicators (+DI and −DI), the Directional Index (DX), and ADX, and is used to measure the strength of price trends.
---

# Average Directional Index (ADX)

Created by J. Welles Wilder, the [Average Directional Movement Index](https://en.wikipedia.org/wiki/Average_directional_movement_index) (ADX) is part of the Directional Movement system (commonly referred to as DMI). This system includes the Positive and Negative Directional Indicators (+DI and −DI), the Directional Index (DX), and ADX, and is used to measure the strength of price trends.  See [References](#references) for the source of the formula.
[[Discuss] &#128172;](https://github.com/facioquo/stock-indicators-dotnet/discussions/270 "Community discussion about this indicator")

<StyleSwitch />

<StockIndicatorChart indicator="Adx" withOverlay />

<div id="streaming"></div>

::: series

```csharp
// C# usage syntax
IReadOnlyList<AdxResult> results =
  bars.ToAdx(lookbackPeriods);
```

:::

::: buffer
Create a buffer list and add each bar as it arrives:

```csharp
AdxList adxList = new(lookbackPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => adxList.Add(bar);

// the list itself holds the results; fills as the handler runs
IReadOnlyList<AdxResult> results = adxList;
```

See [Buffer lists](/guide/styles/buffer) for the full usage guide.
:::

::: stream
Subscribe to a `BarHub` and add each bar as it arrives:

```csharp
BarHub barHub = new();
AdxHub observer = barHub.ToAdxHub(lookbackPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => barHub.Add(bar);

// results fill as the handler runs
IReadOnlyList<AdxResult> results = observer.Results;
```

See [Stream hubs](/guide/styles/stream) for the full usage guide.
:::

## Parameters

| param | description |
| ----- | ----------- |
| `lookbackPeriods`<br>_`int`_ | Number of periods (`N`) to consider.  Must be greater than 1.  Default is 14. |

### Historical price bars requirements

You must have at least `2×N+100` periods of `bars` to cover the [warmup and convergence](https://github.com/facioquo/stock-indicators-dotnet/discussions/688) periods.  We generally recommend you use at least `2×N+250` data points prior to the intended usage date for better precision.

`bars` is a collection of generic `TBar` historical price bars.  It should have a consistent frequency (day, hour, minute, etc).  See [the Guide](/guide/getting-started#historical-bars) for more information.

## Response

::: series

```csharp
IReadOnlyList<AdxResult>
```

- This method returns a time series of all available indicator values for the `bars` provided.
- It always returns the same number of elements as there are in the historical price bars.
- It does not return a single incremental indicator value.
- The first `2×N-1` periods will have `null` values for `Adx` since there's not enough data to calculate.
- The first `3×N-2` periods will have `null` values for `Adxr`.
- Any later period is `null` when incalculable.
:::

::: buffer

```csharp
AdxList : IReadOnlyList<AdxResult>
```

- The list itself holds the results, one for each bar or value added, in timestamp order.
- It keeps up to 100,000 results by default and drops the oldest beyond that; set `MaxListSize` to keep fewer.
- The first `2×N-1` periods will have `null` values for `Adx` since there's not enough data to calculate.
- The first `3×N-2` periods will have `null` values for `Adxr`.
- Any later period is `null` when incalculable.
:::

::: stream

```csharp
IReadOnlyList<AdxResult> results = observer.Results;
```

- `observer.Results` holds the results, one for each bar in the `BarHub` cache, in timestamp order.
- Results update as bars arrive, including bars that arrive late or are revised.
- The cache keeps up to 100,000 results by default; set `maxCacheSize` on the `BarHub` to keep fewer.
- The hub has experimental support for [persisting and restoring state](/guide/styles/stream/persistence): a snapshot captured from its `BarHub` restores it after a restart, when every other hub in that chain supports snapshots too. <Badge type="warning" text="experimental" />
- The first `2×N-1` periods will have `null` values for `Adx` since there's not enough data to calculate.
- The first `3×N-2` periods will have `null` values for `Adxr`.
- Any later period is `null` when incalculable.
:::

::: warning 🚩 ⚞ Convergence warning
The first `2×N+100` periods will have decreasing magnitude, convergence-related precision errors that can be as high as ~5% deviation in indicator values for earlier periods.
:::

### `AdxResult`

| property | description |
| ----- | ----------- |
| `Timestamp`<br>_`DateTime`_ | Date from evaluated `TBar` |
| `Pdi`<br>_`double?`_ | Plus Directional Index (+DI) |
| `Mdi`<br>_`double?`_ | Minus Directional Index (-DI) |
| `Dx`<br>_`double?`_ | Directional Index (DX) |
| `Adx`<br>_`double?`_ | Average Directional Index (ADX) |
| `Adxr`<br>_`double?`_ | Average Directional Index Rating (ADXR), the average of `Adx` and its value `N-1` periods earlier |

## Chaining

This indicator must be generated from `bars` and **cannot** be generated from results of another chain-enabled indicator or method.

::: series
Results can be further processed on `Adx` with additional chain-enabled indicators.

```csharp
// example
var results = bars
    .ToAdx(..)
    .ToRsi(..);
```

See [Chaining indicators](/guide/chaining) for more.
:::

::: buffer
Add each new result to another chain-enabled buffer list to process `Adx` further.

```csharp
// example
AdxList adxList = new(..);
RsiList rsiList = new(..);

void OnBarReceived(IBar bar)
{
    adxList.Add(bar);
    rsiList.Add(adxList[^1]);
}
```

See [Chaining buffer lists](/guide/styles/buffer#chaining-indicators) for more.
:::

::: stream
Subscribe other chain-enabled hubs to it to process `Adx` further.

```csharp
// example
RsiHub observer = barHub
    .ToAdxHub(..)
    .ToRsiHub(..);
```

See [Chaining stream hubs](/guide/styles/stream#chaining-indicators) for more.
:::

## Utilities

::: series

- [.Condense()](/utilities/results#condense)
- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.RemoveWarmupPeriods()](/utilities/results#remove-warmup-periods)
- [.RemoveWarmupPeriods(removePeriods)](/utilities/results#remove-warmup-periods)

:::

::: buffer

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on the list itself, as in `adxList.Find(lookupDate)`. `.Condense()` returns a new list and leaves `adxList` unchanged.

Warmup removal is left out. Once the list is full it drops its oldest results, so trimming by position would remove valid values.
:::

::: stream

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on `observer.Results`, as in `observer.Results.Find(lookupDate)`. `.Condense()` returns a new list and leaves the hub's results unchanged.

Warmup removal is left out. Once the cache is full the hub drops its oldest results, so trimming by position would remove valid values.
:::

See [Utilities and helpers](/utilities/) for more information.

## References

Source: J. Welles Wilder, _New Concepts in Technical Trading Systems_ (Trend Research, 1978), pages 41 to 47.

Where this indicator settles or departs from that source:

- **ADXR lookback:** the text averages today's ADX with the ADX "14 days ago", but the worksheet pairs Day 41 with Day 28, which is 13 periods earlier. `Adxr` follows the worksheet and looks back `N-1` periods.
- **First sums:** the worksheet has no true range or directional movement for the first day, so it starts from the sum of the 13 days that follow. Its first DX is on Day 15 and its first ADX on Day 28. This indicator sums a full `N` periods, so its earliest values differ slightly from the worksheet and then converge.
