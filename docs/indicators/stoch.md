---
title: Stochastic Oscillator
description: Created by George Lane, the Stochastic Oscillator, also known as KDJ Index, is a momentum oscillator that compares current financial market price with recent highs and lows and is presented on a scale of 0 to 100.  %J is also included for the KDJ Index extension.
---

# Stochastic Oscillator

Created by George Lane, the [Stochastic Oscillator](https://en.wikipedia.org/wiki/Stochastic_oscillator), also known as KDJ Index, is a momentum oscillator that compares current price with recent highs and lows and is presented on a scale of 0 to 100.  See [References](#references) for the source of the formula.
[[Discuss] &#128172;](https://github.com/facioquo/stock-indicators-dotnet/discussions/237 "Community discussion about this indicator")

<StyleSwitch />

<StockIndicatorChart indicator="Stoch" withOverlay />

<div id="streaming"></div>

::: series

```csharp
// C# usage syntax (standard)
IReadOnlyList<StochResult> results =
  bars.ToStoch(lookbackPeriods, signalPeriods, smoothPeriods);

// advanced customization
IReadOnlyList<StochResult> results =
  bars.ToStoch(lookbackPeriods, signalPeriods, smoothPeriods,
                  kFactor, dFactor, movingAverageType);
```

:::

::: buffer
Create a buffer list and add each bar as it arrives:

```csharp
StochList stochList = new(lookbackPeriods, signalPeriods, smoothPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => stochList.Add(bar);

// the list itself holds the results; fills as the handler runs
IReadOnlyList<StochResult> results = stochList;
```

See [Buffer lists](/guide/styles/buffer) for the full usage guide.
:::

::: stream
Subscribe to a `BarHub` and add each bar as it arrives:

```csharp
BarHub barHub = new();
StochHub observer = barHub.ToStochHub(lookbackPeriods, signalPeriods, smoothPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => barHub.Add(bar);

// results fill as the handler runs
IReadOnlyList<StochResult> results = observer.Results;
```

See [Stream hubs](/guide/styles/stream) for the full usage guide.
:::

## Parameters

| param | description |
| ----- | ----------- |
| `lookbackPeriods`<br>_`int`_ | Lookback period (`N`) for the oscillator (%K).  Must be greater than 0.  Default is 14. |
| `signalPeriods`<br>_`int`_ | Smoothing period for the signal (%D).  Must be greater than 0.  Default is 3. |
| `smoothPeriods`<br>_`int`_ | Smoothing period (`S`) for the Oscillator (%K).  "Slow" stochastic uses 3, "Fast" stochastic uses 1.  Must be greater than 0.  Default is 3. |
| `kFactor`<br>_`double`_ | Optional. Weight of %K in the %J calculation.  Must be greater than 0. Default is 3. |
| `dFactor`<br>_`double`_ | Optional. Weight of %D in the %J calculation.  Must be greater than 0. Default is 2. |
| `movingAverageType`<br>_`MaType`_ | Optional. Type of moving average (SMA or SMMA) used for smoothing.  See [`MaType` enum options](#matype-enum-options) below.  Default is `MaType.SMA`. |

### Historical price bars requirements

You must have at least `N+S` periods of `bars` to cover the [warmup and convergence](https://github.com/facioquo/stock-indicators-dotnet/discussions/688) periods.

`bars` is a collection of generic `TBar` historical price bars.  It should have a consistent frequency (day, hour, minute, etc).  See [the Guide](/guide/getting-started#historical-bars) for more information.

### `MaType` enum options

These are the supported moving average types:

| enum value | moving average |
| ------------- | ----------------------------------------------------- |
| `MaType.SMA` | [Simple Moving Average](/indicators/sma) (default) |
| `MaType.SMMA` | [Smoothed Moving Average](/indicators/smma) |

## Response

::: series

```csharp
IReadOnlyList<StochResult>
```

- This method returns a time series of all available indicator values for the `bars` provided.
- It always returns the same number of elements as there are in the historical price bars.
- It does not return a single incremental indicator value.
- The first `N+S-2` periods will have `null` Oscillator values since there's not enough data to calculate.
- Any later period is `null` when incalculable.
:::

::: buffer

```csharp
StochList : IReadOnlyList<StochResult>
```

- The list itself holds the results, one for each bar or value added, in timestamp order.
- It keeps up to 100,000 results by default and drops the oldest beyond that; set `MaxListSize` to keep fewer.
- The first `N+S-2` periods will have `null` Oscillator values since there's not enough data to calculate.
- Any later period is `null` when incalculable.
:::

::: stream

```csharp
IReadOnlyList<StochResult> results = observer.Results;
```

- `observer.Results` holds the results, one for each bar in the `BarHub` cache, in timestamp order.
- Results update as bars arrive, including bars that arrive late or are revised.
- The cache keeps up to 100,000 results by default; set `maxCacheSize` on the `BarHub` to keep fewer.
- The hub has experimental support for [persisting and restoring state](/guide/styles/stream/persistence): a snapshot captured from its `BarHub` restores it after a restart, when every other hub in that chain supports snapshots too. <Badge type="warning" text="experimental" />
- The first `N+S-2` periods will have `null` Oscillator values since there's not enough data to calculate.
- Any later period is `null` when incalculable.
:::

::: warning 🚩 ⚞ Convergence warning
The first `N+100` periods will have decreasing magnitude, convergence-related precision errors that can be as high as ~5% deviation in indicator values for earlier periods when using `MaType.SMMA`.  Standard use of `MaType.SMA` does not have convergence-related precision errors.
:::

### `StochResult`

| property | description |
| ----- | ----------- |
| `Timestamp`<br>_`DateTime`_ | Date from evaluated `TBar` |
| `Oscillator` or `K`<br>_`double?`_ | %K Oscillator |
| `Signal` or `D`<br>_`double?`_ | %D Moving average (SMA or SMMA) of Oscillator |
| `PercentJ` or `J`<br>_`double?`_ | %J is the weighted divergence of %K and %D: `%J = kFactor × %K - dFactor × %D` |

Note: aliases of `K`, `D`, and `J` are also provided.  They can be used interchangeably with the standard outputs.

## Chaining

This indicator must be generated from `bars` and **cannot** be generated from results of another chain-enabled indicator or method.

::: series
Results can be further processed on `Oscillator` with additional chain-enabled indicators.

```csharp
// example
var results = bars
    .ToStoch(..)
    .ToSlope(..);
```

See [Chaining indicators](/guide/chaining) for more.
:::

::: buffer
Add each new result to another chain-enabled buffer list to process `Oscillator` further.

```csharp
// example
StochList stochList = new(..);
SlopeList slopeList = new(..);

void OnBarReceived(IBar bar)
{
    stochList.Add(bar);
    slopeList.Add(stochList[^1]);
}
```

See [Chaining buffer lists](/guide/styles/buffer#chaining-indicators) for more.
:::

::: stream
Stream hub results **cannot** be further chained with additional hubs.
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

Call these on the list itself, as in `stochList.Find(lookupDate)`. `.Condense()` returns a new list and leaves `stochList` unchanged.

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

Source: George Lane's stochastic oscillator, as two books describe it. His own account, "Lane's Stochastics" (_Technical Analysis of Stocks & Commodities_, 1984), was not available to us.

- John J. Murphy, _Technical Analysis of the Financial Markets_ (New York Institute of Finance, 1999), pages 246 and 247.
- Perry J. Kaufman, _Trading Systems and Methods_, 5th edition (Wiley, 2013), pages 392 and 393.

Where this indicator adds to those sources:

- **SMMA smoothing:** both books smooth %K and %D with simple averages. `MaType.SMMA` starts from the simple average of its first values and smooths from the next period, as J. Welles Wilder does for ADX in _New Concepts in Technical Trading Systems_ (Trend Research, 1978), page 44.
- **%J:** the KDJ Index is a later extension, and we have not found an original publication for it. `kFactor` and `dFactor` set its weights.
