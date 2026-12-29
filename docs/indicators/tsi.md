---
title: True Strength Index (TSI)
description: Created by William Blau, the True Strength Index is a momentum oscillator that uses a series of exponential moving averages to depicts trends in price changes.
---

# True Strength Index (TSI)

Created by William Blau, the [True Strength Index](https://en.wikipedia.org/wiki/True_strength_index) is a momentum oscillator that uses a series of exponential moving averages to depicts trends in price changes.
[[Discuss] &#128172;](https://github.com/facioquo/stock-indicators-dotnet/discussions/300 "Community discussion about this indicator")

<StyleSwitch />

<StockIndicatorChart indicator="Tsi" withOverlay />

<div id="streaming"></div>

::: series

```csharp
// C# usage syntax
IReadOnlyList<TsiResult> results =
  bars.ToTsi(lookbackPeriods, smoothPeriods, signalPeriods);
```

:::

::: buffer
Create a buffer list and add each bar as it arrives:

```csharp
TsiList tsiList = new(lookbackPeriods, smoothPeriods, signalPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => tsiList.Add(bar);

// the list itself holds the results; fills as the handler runs
IReadOnlyList<TsiResult> results = tsiList;
```

See [Buffer lists](/guide/styles/buffer) for the full usage guide.
:::

::: stream
Subscribe to a `BarHub` and add each bar as it arrives:

```csharp
BarHub barHub = new();
TsiHub observer = barHub.ToTsiHub(lookbackPeriods, smoothPeriods, signalPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => barHub.Add(bar);

// results fill as the handler runs
IReadOnlyList<TsiResult> results = observer.Results;
```

See [Stream hubs](/guide/styles/stream) for the full usage guide.
:::

## Parameters

| param | description |
| ----- | ----------- |
| `lookbackPeriods`<br>_`int`_ | Number of periods (`N`) for the first EMA.  Must be greater than 0.  Default is 25. |
| `smoothPeriods`<br>_`int`_ | Number of periods (`M`) for the second smoothing.  Must be greater than 0.  Default is 13. |
| `signalPeriods`<br>_`int`_ | Number of periods (`S`) in the TSI moving average.  Must be greater than or equal to 0.  Default is 7. |

### Historical price bars requirements

You must have at least `N+M+100` periods of `bars` to cover the [warmup and convergence](https://github.com/facioquo/stock-indicators-dotnet/discussions/688) periods.  Since this uses a two-stage EMA smoothing technique, we recommend you use at least `N+M+250` data points prior to the intended usage date for better precision.

`bars` is a collection of generic `TBar` historical price bars.  It should have a consistent frequency (day, hour, minute, etc).  See [the Guide](/guide/getting-started#historical-bars) for more information.

## Response

::: series

```csharp
IReadOnlyList<TsiResult>
```

- This method returns a time series of all available indicator values for the `bars` provided.
- It always returns the same number of elements as there are in the historical price bars.
- It does not return a single incremental indicator value.
- The first `N+M-1` periods will have `null` values since there's not enough data to calculate.
- `Signal` will be `null` for all periods if `signalPeriods=0`.
:::

::: buffer

```csharp
TsiList : IReadOnlyList<TsiResult>
```

- The list itself holds the results, one for each bar or value added, in timestamp order.
- It keeps up to 100,000 results by default and drops the oldest beyond that; set `MaxListSize` to keep fewer.
- The first `N+M-1` periods will have `null` values since there's not enough data to calculate.
- `Signal` will be `null` for all periods if `signalPeriods=0`.
:::

::: stream

```csharp
IReadOnlyList<TsiResult> results = observer.Results;
```

- `observer.Results` holds the results, one for each bar in the `BarHub` cache, in timestamp order.
- Results update as bars arrive, including bars that arrive late or are revised.
- The cache keeps up to 100,000 results by default; set `maxCacheSize` on the `BarHub` to keep fewer.
- The hub has experimental support for [persisting and restoring state](/guide/styles/stream/persistence): a snapshot captured from its `BarHub` restores it after a restart, when every other hub in that chain supports snapshots too. <Badge type="warning" text="experimental" />
- The first `N+M-1` periods will have `null` values since there's not enough data to calculate.
- `Signal` will be `null` for all periods if `signalPeriods=0`.
:::

::: warning 🚩 ⚞ Convergence warning
The first `N+M+250` periods will have decreasing magnitude, convergence-related precision errors that can be as high as ~5% deviation in indicator values for earlier periods.
:::

### `TsiResult`

| property | description |
| ----- | ----------- |
| `Timestamp`<br>_`DateTime`_ | Date from evaluated `TBar` |
| `Tsi`<br>_`double?`_ | True Strength Index |
| `Signal`<br>_`double?`_ | Signal line (EMA of TSI) |

## Chaining

::: series
This indicator may be generated from any chain-enabled indicator or method.

```csharp
// example
var results = bars
    .Use(CandlePart.HL2)
    .ToTsi(..);
```

Results can be further processed on `Tsi` with additional chain-enabled indicators.

```csharp
// example
var results = bars
    .ToTsi(..)
    .ToSlope(..);
```

See [Chaining indicators](/guide/chaining) for more.
:::

::: buffer
This indicator may be generated from results of another chain-enabled buffer list.  Add each new result to it yourself.

```csharp
// example
SmaList smaList = new(..);
TsiList tsiList = new(..);

void OnBarReceived(IBar bar)
{
    smaList.Add(bar);
    tsiList.Add(smaList[^1]);
}
```

Add each new result to another chain-enabled buffer list to process `Tsi` further.

```csharp
// example
TsiList tsiList = new(..);
SlopeList slopeList = new(..);

void OnBarReceived(IBar bar)
{
    tsiList.Add(bar);
    slopeList.Add(tsiList[^1]);
}
```

See [Chaining buffer lists](/guide/styles/buffer#chaining-indicators) for more.
:::

::: stream
This indicator may be subscribed to any chain-enabled hub.

```csharp
// example
TsiHub observer = barHub
    .ToBarPartHub(CandlePart.HL2)
    .ToTsiHub(..);
```

Subscribe other chain-enabled hubs to it to process `Tsi` further.

```csharp
// example
SlopeHub observer = barHub
    .ToTsiHub(..)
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

Call these on the list itself, as in `tsiList.Find(lookupDate)`. `.Condense()` returns a new list and leaves `tsiList` unchanged.

Warmup removal is left out. Once the list is full it drops its oldest results, so trimming by position would remove valid values.
:::

::: stream

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on `observer.Results`, as in `observer.Results.Find(lookupDate)`. `.Condense()` returns a new list and leaves the hub's results unchanged.

Warmup removal is left out. Once the cache is full the hub drops its oldest results, so trimming by position would remove valid values.
:::

See [Utilities and helpers](/utilities/) for more information.
