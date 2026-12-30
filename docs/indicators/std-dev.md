---
title: Standard deviation (volatility)
description: Standard deviation represents the volatility of historical financial market prices.  It is also known as Historical Volatility (HV), includes Z-score.
---

# Standard deviation (σ, volatility)

[Standard deviation](https://en.wikipedia.org/wiki/Standard_deviation) of price over a rolling lookback window.  Also known as Historical Volatility (HV), includes Z-score.
[[Discuss] &#128172;](https://github.com/facioquo/stock-indicators-dotnet/discussions/239 "Community discussion about this indicator")

<StyleSwitch />

<StockIndicatorChart indicator="StdDev" withOverlay />
<StockIndicatorChart indicator="StdDevZScore" />

<div id="streaming"></div>

::: series

```csharp
// C# usage syntax
IReadOnlyList<StdDevResult> results =
  bars.ToStdDev(lookbackPeriods);
```

:::

::: buffer
Create a buffer list and add each bar as it arrives:

```csharp
StdDevList stdDevList = new(lookbackPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => stdDevList.Add(bar);

// the list itself holds the results; fills as the handler runs
IReadOnlyList<StdDevResult> results = stdDevList;
```

See [Buffer lists](/guide/styles/buffer) for the full usage guide.
:::

::: stream
Subscribe to a `BarHub` and add each bar as it arrives:

```csharp
BarHub barHub = new();
StdDevHub observer = barHub.ToStdDevHub(lookbackPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => barHub.Add(bar);

// results fill as the handler runs
IReadOnlyList<StdDevResult> results = observer.Results;
```

See [Stream hubs](/guide/styles/stream) for the full usage guide.
:::

## Parameters

| param | description |
| ----- | ----------- |
| `lookbackPeriods`<br>_`int`_ | Number of periods (`N`) in the lookback period.  Must be greater than 1 to calculate; however we suggest a larger period for statistically appropriate sample size.  Default is 14. |

### Historical price bars requirements

You must have at least `N` periods of `bars` to cover the warmup periods.

`bars` is a collection of generic `TBar` historical price bars.  It should have a consistent frequency (day, hour, minute, etc).  See [the Guide](/guide/getting-started#historical-bars) for more information.

## Response

::: series

```csharp
IReadOnlyList<StdDevResult>
```

- This method returns a time series of all available indicator values for the `bars` provided.
- It always returns the same number of elements as there are in the historical price bars.
- It does not return a single incremental indicator value.
- The first `N-1` periods will have `null` values since there's not enough data to calculate.
:::

::: buffer

```csharp
StdDevList : IReadOnlyList<StdDevResult>
```

- The list itself holds the results, one for each bar or value added, in timestamp order.
- It keeps up to 100,000 results by default and drops the oldest beyond that; set `MaxListSize` to keep fewer.
- The first `N-1` periods will have `null` values since there's not enough data to calculate.
:::

::: stream

```csharp
IReadOnlyList<StdDevResult> results = observer.Results;
```

- `observer.Results` holds the results, one for each bar in the `BarHub` cache, in timestamp order.
- Results update as bars arrive, including bars that arrive late or are revised.
- The cache keeps up to 100,000 results by default; set `maxCacheSize` on the `BarHub` to keep fewer.
- The hub has experimental support for [persisting and restoring state](/guide/styles/stream/persistence): a snapshot captured from its `BarHub` restores it after a restart, when every other hub in that chain supports snapshots too. <Badge type="warning" text="experimental" />
- The first `N-1` periods will have `null` values since there's not enough data to calculate.
:::

### `StdDevResult`

| property | description |
| ----- | ----------- |
| `Timestamp`<br>_`DateTime`_ | Date from evaluated `TBar` |
| `StdDev`<br>_`double?`_ | Standard deviation of price |
| `Mean`<br>_`double?`_ | Mean value of price |
| `ZScore`<br>_`double?`_ | Z-score of current price (number of standard deviations from mean) |

## Chaining

::: series
This indicator may be generated from any chain-enabled indicator or method.

```csharp
// example
var results = bars
    .Use(CandlePart.HL2)
    .ToStdDev(..);
```

Results can be further processed on `StdDev` with additional chain-enabled indicators.

```csharp
// example
var results = bars
    .ToStdDev(..)
    .ToSlope(..);
```

See [Chaining indicators](/guide/chaining) for more.
:::

::: buffer
This indicator may be generated from results of another chain-enabled buffer list.  Add each new result to it yourself.

```csharp
// example
SmaList smaList = new(..);
StdDevList stdDevList = new(..);

void OnBarReceived(IBar bar)
{
    smaList.Add(bar);
    stdDevList.Add(smaList[^1]);
}
```

Add each new result to another chain-enabled buffer list to process `StdDev` further.

```csharp
// example
StdDevList stdDevList = new(..);
SlopeList slopeList = new(..);

void OnBarReceived(IBar bar)
{
    stdDevList.Add(bar);
    slopeList.Add(stdDevList[^1]);
}
```

See [Chaining buffer lists](/guide/styles/buffer#chaining-indicators) for more.
:::

::: stream
This indicator may be subscribed to any chain-enabled hub.

```csharp
// example
StdDevHub observer = barHub
    .ToBarPartHub(CandlePart.HL2)
    .ToStdDevHub(..);
```

Subscribe other chain-enabled hubs to it to process `StdDev` further.

```csharp
// example
SlopeHub observer = barHub
    .ToStdDevHub(..)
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

Call these on the list itself, as in `stdDevList.Find(lookupDate)`. `.Condense()` returns a new list and leaves `stdDevList` unchanged.

Warmup removal is left out. Once the list is full it drops its oldest results, so trimming by position would remove valid values.
:::

::: stream

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on `observer.Results`, as in `observer.Results.Find(lookupDate)`. `.Condense()` returns a new list and leaves the hub's results unchanged.

Warmup removal is left out. Once the cache is full the hub drops its oldest results, so trimming by position would remove valid values.
:::

See [Utilities and helpers](/utilities/) for more information.
