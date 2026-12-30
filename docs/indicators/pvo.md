---
title: Percentage Volume Oscillator (PVO)
description: The Percentage Volume Oscillator is a simple oscillator view of the rate of change between two converging / diverging exponential moving averages of Volume.  It is presented similarly to MACD.
---

# Percentage Volume Oscillator (PVO)

The [Percentage Volume Oscillator](https://www.google.com/search?q=Percentage+Volume+Oscillator+(PVO)) is a simple oscillator view of the rate of change between two converging / diverging exponential moving averages of Volume.
[[Discuss] &#128172;](https://github.com/facioquo/stock-indicators-dotnet/discussions/305 "Community discussion about this indicator")

<StyleSwitch />

<StockIndicatorChart indicator="Pvo" withOverlay />

<div id="streaming"></div>

::: series

```csharp
// C# usage syntax
IReadOnlyList<PvoResult> results =
  bars.ToPvo(fastPeriods, slowPeriods, signalPeriods);
```

:::

::: buffer
Create a buffer list and add each bar as it arrives:

```csharp
PvoList pvoList = new(fastPeriods, slowPeriods, signalPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => pvoList.Add(bar);

// the list itself holds the results; fills as the handler runs
IReadOnlyList<PvoResult> results = pvoList;
```

See [Buffer lists](/guide/styles/buffer) for the full usage guide.
:::

::: stream
Subscribe to a `BarHub` and add each bar as it arrives:

```csharp
BarHub barHub = new();
PvoHub observer = barHub.ToPvoHub(fastPeriods, slowPeriods, signalPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => barHub.Add(bar);

// results fill as the handler runs
IReadOnlyList<PvoResult> results = observer.Results;
```

See [Stream hubs](/guide/styles/stream) for the full usage guide.
:::

## Parameters

| param | description |
| ----- | ----------- |
| `fastPeriods`<br>_`int`_ | Number of periods (`F`) for the faster moving average.  Must be greater than 0.  Default is 12. |
| `slowPeriods`<br>_`int`_ | Number of periods (`S`) for the slower moving average.  Must be greater than `fastPeriods`.  Default is 26. |
| `signalPeriods`<br>_`int`_ | Number of periods (`P`) for the moving average of PVO.  Must be greater than 0.  Default is 9. |

### Historical price bars requirements

You must have at least `2×(S+P)` or `S+P+100` worth of `bars`, whichever is more, to cover the [warmup and convergence](https://github.com/facioquo/stock-indicators-dotnet/discussions/688) periods.  Since this uses a smoothing technique, we recommend you use at least `S+P+250` data points prior to the intended usage date for better precision.

`bars` is a collection of generic `TBar` historical price bars.  It should have a consistent frequency (day, hour, minute, etc).  See [the Guide](/guide/getting-started#historical-bars) for more information.

## Response

::: series

```csharp
IReadOnlyList<PvoResult>
```

- This method returns a time series of all available indicator values for the `bars` provided.
- It always returns the same number of elements as there are in the historical price bars.
- It does not return a single incremental indicator value.
- The first `S-1` slow periods will have `null` values since there's not enough data to calculate.
:::

::: buffer

```csharp
PvoList : IReadOnlyList<PvoResult>
```

- The list itself holds the results, one for each bar or value added, in timestamp order.
- It keeps up to 100,000 results by default and drops the oldest beyond that; set `MaxListSize` to keep fewer.
- The first `S-1` slow periods will have `null` values since there's not enough data to calculate.
:::

::: stream

```csharp
IReadOnlyList<PvoResult> results = observer.Results;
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

### `PvoResult`

| property | description |
| ----- | ----------- |
| `Timestamp`<br>_`DateTime`_ | Date from evaluated `TBar` |
| `Pvo`<br>_`double?`_ | Normalized difference between two Volume moving averages |
| `Signal`<br>_`double?`_ | Moving average of the `Pvo` line |
| `Histogram`<br>_`double?`_ | Gap between the `Pvo` and `Signal` line |

## Chaining

::: series
This indicator must be generated from `bars` and **cannot** be generated from results of another chain-enabled indicator or method.

Results can be further processed on `Pvo` with additional chain-enabled indicators.

```csharp
// example
var results = bars
    .ToPvo(..)
    .ToSlope(..);
```

See [Chaining indicators](/guide/chaining) for more.
:::

::: buffer
This indicator must be generated from `bars` and **cannot** be generated from results of another chain-enabled indicator or method.

Add each new result to another chain-enabled buffer list to process `Pvo` further.

```csharp
// example
PvoList pvoList = new(..);
SlopeList slopeList = new(..);

void OnBarReceived(IBar bar)
{
    pvoList.Add(bar);
    slopeList.Add(pvoList[^1]);
}
```

See [Chaining buffer lists](/guide/styles/buffer#chaining-indicators) for more.
:::

::: stream
This indicator may be subscribed to any chain-enabled hub, such as a volume bar part.

```csharp
// example
PvoHub observer = barHub
    .ToBarPartHub(CandlePart.Volume)
    .ToPvoHub(..);
```

Subscribe other chain-enabled hubs to it to process `Pvo` further.

```csharp
// example
SlopeHub observer = barHub
    .ToPvoHub(..)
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

Call these on the list itself, as in `pvoList.Find(lookupDate)`. `.Condense()` returns a new list and leaves `pvoList` unchanged.

Warmup removal is left out. Once the list is full it drops its oldest results, so trimming by position would remove valid values.
:::

::: stream

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on `observer.Results`, as in `observer.Results.Find(lookupDate)`. `.Condense()` returns a new list and leaves the hub's results unchanged.

Warmup removal is left out. Once the cache is full the hub drops its oldest results, so trimming by position would remove valid values.
:::

See [Utilities and helpers](/utilities/) for more information.
