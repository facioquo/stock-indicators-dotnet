---
title: Moving Average Convergence / Divergence (MACD)
description: Created by Gerald Appel, MACD is a simple oscillator view of two converging / diverging exponential moving averages and their differences.
---

# Moving Average Convergence / Divergence (MACD)

Created by Gerald Appel, [MACD](https://en.wikipedia.org/wiki/MACD) is a simple oscillator view of two converging / diverging exponential moving averages and their differences.
[[Discuss] &#128172;](https://github.com/facioquo/stock-indicators-dotnet/discussions/248 "Community discussion about this indicator")

<StyleSwitch />

<StockIndicatorChart indicator="Macd" withOverlay />

<div id="streaming"></div>

::: series

```csharp
// C# usage syntax (with Close price)
IReadOnlyList<MacdResult> results =
  bars.ToMacd(fastPeriods, slowPeriods, signalPeriods);
```

:::

::: buffer
Create a buffer list and add each bar as it arrives:

```csharp
MacdList macdList = new(fastPeriods, slowPeriods, signalPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => macdList.Add(bar);

// the list itself holds the results; fills as the handler runs
IReadOnlyList<MacdResult> results = macdList;
```

See [Buffer lists](/guide/styles/buffer) for the full usage guide.
:::

::: stream
Subscribe to a `BarHub` and add each bar as it arrives:

```csharp
BarHub barHub = new();
MacdHub observer = barHub.ToMacdHub(fastPeriods, slowPeriods, signalPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => barHub.Add(bar);

// results fill as the handler runs
IReadOnlyList<MacdResult> results = observer.Results;
```

See [Stream hubs](/guide/styles/stream) for the full usage guide.
:::

## Parameters

| param | description |
| ----- | ----------- |
| `fastPeriods`<br>_`int`_ | Number of periods (`F`) for the faster moving average. Must be greater than 0. Default is 12. |
| `slowPeriods`<br>_`int`_ | Number of periods (`S`) for the slower moving average. Must be greater than `fastPeriods`. Default is 26. |
| `signalPeriods`<br>_`int`_ | Number of periods (`P`) for the moving average of MACD. Must be greater than 0. Default is 9. |

### Historical price bars requirements

You must have at least `2×(S+P)` or `S+P+100` worth of `bars`, whichever is more, to cover the [warmup and convergence](https://github.com/facioquo/stock-indicators-dotnet/discussions/688) periods.  Since this uses a smoothing technique, we recommend you use at least `S+P+250` data points prior to the intended usage date for better precision.

`bars` is a collection of generic `TBar` historical price bars.  It should have a consistent frequency (day, hour, minute, etc).  See [the Guide](/guide/getting-started#historical-bars) for more information.

## Response

::: series

```csharp
IReadOnlyList<MacdResult>
```

- This method returns a time series of all available indicator values for the `bars` provided.
- It always returns the same number of elements as there are in the historical price bars.
- It does not return a single incremental indicator value.
- The first `S-1` slow periods will have `null` values since there's not enough data to calculate.
:::

::: buffer

```csharp
MacdList : IReadOnlyList<MacdResult>
```

- The list itself holds the results, one for each bar or value added, in timestamp order.
- It keeps up to 100,000 results by default and drops the oldest beyond that; set `MaxListSize` to keep fewer.
- The first `S-1` slow periods will have `null` values since there's not enough data to calculate.
:::

::: stream

```csharp
IReadOnlyList<MacdResult> results = observer.Results;
```

- `observer.Results` holds the results, one for each bar in the `BarHub` cache, in timestamp order.
- Results update as bars arrive, including bars that arrive late or are revised.
- The cache keeps up to 100,000 results by default; set `maxCacheSize` on the `BarHub` to keep fewer.
- The hub has experimental support for [persisting and restoring state](/guide/styles/stream/persistence): a snapshot captured from its `BarHub` restores it after a restart, when every other hub in that chain supports snapshots too. <Badge type="warning" text="experimental" />
- The first `S-1` slow periods will have `null` values since there's not enough data to calculate.
:::

::: warning 🚩 ⚞ Convergence warning
The first `S+P+250` periods will have decreasing magnitude, convergence-related precision errors that can be as high as ~5% deviation in indicator values for earlier periods.
:::

### `MacdResult`

| property | description |
| ----- | ----------- |
| `Timestamp`<br>_`DateTime`_ | Date from evaluated `TBar` |
| `Macd`<br>_`double?`_ | The MACD line is the difference between slow and fast moving averages (`MACD = FastEma - SlowEma`) |
| `Signal`<br>_`double?`_ | Moving average of the `MACD` line |
| `Histogram`<br>_`double?`_ | Gap between the `MACD` and `Signal` line |
| `FastEma`<br>_`double?`_ | Fast Exponential Moving Average |
| `SlowEma`<br>_`double?`_ | Slow Exponential Moving Average |

## Chaining

::: series
This indicator may be generated from any chain-enabled indicator or method.

```csharp
// example
var results = bars
    .Use(CandlePart.HL2)
    .ToMacd(..);
```

Results can be further processed on `Macd` with additional chain-enabled indicators.

```csharp
// example
var results = bars
    .ToMacd(..)
    .ToSlope(..);
```

See [Chaining indicators](/guide/chaining) for more.
:::

::: buffer
This indicator may be generated from results of another chain-enabled buffer list.  Add each new result to it yourself.

```csharp
// example
SmaList smaList = new(..);
MacdList macdList = new(..);

void OnBarReceived(IBar bar)
{
    smaList.Add(bar);
    macdList.Add(smaList[^1]);
}
```

Add each new result to another chain-enabled buffer list to process `Macd` further.

```csharp
// example
MacdList macdList = new(..);
SlopeList slopeList = new(..);

void OnBarReceived(IBar bar)
{
    macdList.Add(bar);
    slopeList.Add(macdList[^1]);
}
```

See [Chaining buffer lists](/guide/styles/buffer#chaining-indicators) for more.
:::

::: stream
This indicator may be subscribed to any chain-enabled hub.

```csharp
// example
MacdHub observer = barHub
    .ToBarPartHub(CandlePart.HL2)
    .ToMacdHub(..);
```

Subscribe other chain-enabled hubs to it to process `Macd` further.

```csharp
// example
SlopeHub observer = barHub
    .ToMacdHub(..)
    .ToSlopeHub(..);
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

Call these on the list itself, as in `macdList.Find(lookupDate)`. `.Condense()` returns a new list and leaves `macdList` unchanged.

Warmup removal is left out. Once the list is full it drops its oldest results, so trimming by position would remove valid values.
:::

::: stream

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on `observer.Results`, as in `observer.Results.Find(lookupDate)`. `.Condense()` returns a new list and leaves the hub's results unchanged.

Warmup removal is left out. Once the cache is full the hub drops its oldest results, so trimming by position would remove valid values.
:::

See [Utilities and helpers](/utilities/) for more information.
