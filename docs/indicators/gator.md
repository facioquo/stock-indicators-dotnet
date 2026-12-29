---
title: Gator Oscillator
description: Created by Bill Williams, the Gator Oscillator is an expanded oscillator view of Williams Alligator's three moving averages.
---

# Gator Oscillator

Created by Bill Williams, the Gator Oscillator is an expanded oscillator view of [Williams Alligator](/indicators/alligator)'s three moving averages. [[Discuss] &#128172;](https://github.com/facioquo/stock-indicators-dotnet/discussions/385 "Community discussion about this indicator")

<StyleSwitch />

<StockIndicatorChart indicator="Gator" withOverlay />

<div id="streaming"></div>

::: series

```csharp
// C# usage syntax
IReadOnlyList<GatorResult> results =
  bars.ToGator();

// with custom Alligator configuration
IReadOnlyList<GatorResult> results = bars
  .ToAlligator([see Alligator docs])
  .ToGator();
```

:::

::: buffer
Create a buffer list and add each bar as it arrives:

```csharp
GatorList gatorList = new();

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => gatorList.Add(bar);

// the list itself holds the results; fills as the handler runs
IReadOnlyList<GatorResult> results = gatorList;
```

See [Buffer lists](/guide/styles/buffer) for the full usage guide.
:::

::: stream
Subscribe to a `BarHub` and add each bar as it arrives:

```csharp
BarHub barHub = new();
GatorHub observer = barHub.ToGatorHub();

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => barHub.Add(bar);

// results fill as the handler runs
IReadOnlyList<GatorResult> results = observer.Results;
```

::: info Compound hub
The Gator hub is based on the Alligator indicator. When the Gator hub is chained from an existing `AlligatorHub` instance it will reuse the existing Alligator hub values rather than creating its own internal Alligator calculations. **This is not a normal chaining model.**

```csharp
// creates an internal Alligator hub
var gatorHub = bars
  .ToGatorHub();

// this is helpful in cases where you have an independent 
// Alligator hub and do not want to create duplicate copies

var alligatorHub = bars
  .ToAlligatorHub();

// does not create 2nd internal huba separate internal Alligator hub
var gatorHub = alligatorHub
  .ToGatorHub();  // does not create 2nd internal hub

// ❌ Alligator → [ Alligator ] → Gator
// ✅ Alligator → Gator
```

:::

See [Stream hubs](/guide/styles/stream) for the full usage guide.
:::

## Historical price bars requirements

If using default settings, you must have at least 121 periods of `bars` to cover the [warmup and convergence](https://github.com/facioquo/stock-indicators-dotnet/discussions/688) periods. Since this uses a smoothing technique, we recommend you use at least 271 data points prior to the intended usage date for better precision.  If using a custom Alligator configuration, see [Alligator documentation](/indicators/alligator#historical-price-bars-requirements) for Historical price bars requirements.

`bars` is a collection of generic `TBar` historical price bars.  It should have a consistent frequency (day, hour, minute, etc).  See [the Guide](/guide/getting-started#historical-bars) for more information.

## Response

::: series

```csharp
IReadOnlyList<GatorResult>
```

- This method returns a time series of all available indicator values for the `bars` provided.
- It always returns the same number of elements as there are in the historical price bars.
- It does not return a single incremental indicator value.
- The first 10-20 periods will have `null` values since there's not enough data to calculate.
:::

::: buffer

```csharp
GatorList : IReadOnlyList<GatorResult>
```

- The list itself holds the results, one for each bar or value added, in timestamp order.
- It keeps up to 100,000 results by default and drops the oldest beyond that; set `MaxListSize` to keep fewer.
- The first 10-20 periods will have `null` values since there's not enough data to calculate.
:::

::: stream

```csharp
IReadOnlyList<GatorResult> results = observer.Results;
```

- `observer.Results` holds the results, one for each bar in the `BarHub` cache, in timestamp order.
- Results update as bars arrive, including bars that arrive late or are revised.
- The cache keeps up to 100,000 results by default; set `maxCacheSize` on the `BarHub` to keep fewer.
- The hub has experimental support for [persisting and restoring state](/guide/styles/stream/persistence): a snapshot captured from its `BarHub` restores it after a restart, when every other hub in that chain supports snapshots too. <Badge type="warning" text="experimental" />
- The first 10-20 periods will have `null` values since there's not enough data to calculate.
:::

::: warning 🚩 ⚞ Convergence warning
The first 150 periods will have decreasing magnitude, convergence-related precision errors that can be as high as ~5% deviation in indicator values for earlier periods.
:::

### `GatorResult`

| property | description |
| ----- | ----------- |
| `Timestamp`<br>_`DateTime`_ | Date from evaluated `TBar` |
| `Upper`<br>_`double?`_ | Absolute value of Alligator `Jaw-Teeth` |
| `Lower`<br>_`double?`_ | Absolute value of Alligator `Lips-Teeth` |
| `UpperIsExpanding`<br>_`bool?`_ | Upper value is growing |
| `LowerIsExpanding`<br>_`bool?`_ | Lower value is growing |

## Chaining

Results **cannot** be further chained with additional transforms.

::: series
This indicator may be generated from any chain-enabled indicator or method.

```csharp
// example
var results = bars
    .Use(CandlePart.HLC3)
    .ToGator();
```

See [Chaining indicators](/guide/chaining) for more.
:::

::: buffer
This indicator may be generated from results of another chain-enabled buffer list.  Add each new result to it yourself.

```csharp
// example
SmaList smaList = new(..);
GatorList gatorList = new();

void OnBarReceived(IBar bar)
{
    smaList.Add(bar);
    gatorList.Add(smaList[^1]);
}
```

See [Chaining buffer lists](/guide/styles/buffer#chaining-indicators) for more.
:::

::: stream
This indicator may be subscribed to any chain-enabled hub.

```csharp
// example
GatorHub observer = barHub
    .ToBarPartHub(CandlePart.HLC3)
    .ToGatorHub();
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

Call these on the list itself, as in `gatorList.Find(lookupDate)`. `.Condense()` returns a new list and leaves `gatorList` unchanged.

Warmup removal is left out. Once the list is full it drops its oldest results, so trimming by position would remove valid values.
:::

::: stream

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on `observer.Results`, as in `observer.Results.Find(lookupDate)`. `.Condense()` returns a new list and leaves the hub's results unchanged.

Warmup removal is left out. Once the cache is full the hub drops its oldest results, so trimming by position would remove valid values.
:::

See [Utilities and helpers](/utilities/) for more information.
