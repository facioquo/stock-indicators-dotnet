---
title: Inverted Hammer
description: Inverted Hammer is a single-bar candlestick pattern with a small body at the bottom of its range and a long upper wick.  It is a bullish signal in a downtrend and a bearish signal in an uptrend.
---

# Inverted Hammer {#inverted-hammer-indicator}

[Inverted Hammer](https://en.wikipedia.org/wiki/Candlestick_pattern) is a single-bar candlestick pattern with a small body at the bottom of its range, a long upper wick, and little or no lower wick.  It is a bullish signal in a downtrend and a bearish signal in an uptrend.
[[Discuss] &#128172;](https://github.com/facioquo/stock-indicators-dotnet/discussions/220 "Community discussion about this indicator")

<StyleSwitch />

<div id="streaming"></div>

::: series

```csharp
// C# usage syntax
IReadOnlyList<CandleResult> results =
  bars.ToInvertedHammer(minWickRatio, maxOppositeWickPercent, trendPeriods);
```

:::

::: buffer
Create a buffer list and add each bar as it arrives:

```csharp
InvertedHammerList invertedHammerList = new(minWickRatio, maxOppositeWickPercent, trendPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => invertedHammerList.Add(bar);

// the list itself holds the results; fills as the handler runs
IReadOnlyList<CandleResult> results = invertedHammerList;
```

See [Buffer lists](/guide/styles/buffer) for the full usage guide.
:::

::: stream
Subscribe to a `BarHub` and add each bar as it arrives:

```csharp
BarHub barHub = new();
InvertedHammerHub observer = barHub.ToInvertedHammerHub(minWickRatio, maxOppositeWickPercent, trendPeriods);

// call from your WebSocket or SSE message handler
void OnBarReceived(IBar bar) => barHub.Add(bar);

// results fill as the handler runs
IReadOnlyList<CandleResult> results = observer.Results;
```

See [Stream hubs](/guide/styles/stream) for the full usage guide.
:::

## Parameters

| param | description |
| ----- | ----------- |
| `minWickRatio`<br>_`double`_ | Optional.  Minimum upper wick size as a multiple of the body size.  Must be between 2 and 5, if specified.  Default is 2. |
| `maxOppositeWickPercent`<br>_`double`_ | Optional.  Maximum lower wick size as a percent of total candle size.  Example: 10% would be entered as 10 (not 0.10).  Must be between 0 and 20, if specified.  Default is 10. |
| `trendPeriods`<br>_`int`_ | Optional.  Number of periods (`T`) in the [EMA](/indicators/ema) of `Close` price that sets the trend.  Must be greater than 1, if specified.  Default is 10. |

A candle has the Inverted Hammer shape when all of these are true:

- `High` is greater than `Low`.
- The upper wick is at least `minWickRatio` times the body.  A candle where `Open` equals `Close` has no body and can still match.
- The lower wick is at most `maxOppositeWickPercent` of the total candle size (`High` minus `Low`).

A candle exactly on a limit has the shape.  The color of the body does not matter.

### Historical price bars requirements

You must have at least `T+1` periods of `bars` to cover the warmup periods; however, more is typically provided since this is a chartable candlestick pattern.  Since the trend uses a smoothing technique, we recommend you use at least `T+100` data points prior to the intended usage date for better precision.

`bars` is a collection of generic `TBar` historical price bars.  It should have a consistent frequency (day, hour, minute, etc).  See [the Guide](/guide/getting-started#historical-bars) for more information.

## Response

::: series

```csharp
IReadOnlyList<CandleResult>
```

- This method returns a time series of all available indicator values for the `bars` provided.
- It always returns the same number of elements as there are in the historical price bars.
- It does not return a single incremental indicator value.
- The first `T` periods will have `Match.None` values since there's not enough data to set the trend.
- The candlestick pattern is indicated on dates where `Match` is `Match.BullSignal` or `Match.BearSignal`, and confirmed where it is `Match.BullConfirmed` or `Match.BearConfirmed`.
- `Price` is `Close` price; however, all OHLCV elements are included in `CandleProperties`.
- An intrinsic confirmation signal is provided for this pattern.  There is no basis.
:::

::: buffer

```csharp
InvertedHammerList : IReadOnlyList<CandleResult>
```

- The list itself holds the results, one for each bar or value added, in timestamp order.
- It keeps up to 100,000 results by default and drops the oldest beyond that; set `MaxListSize` to keep fewer.
- The first `T` periods will have `Match.None` values since there's not enough data to set the trend.
- The candlestick pattern is indicated on dates where `Match` is `Match.BullSignal` or `Match.BearSignal`, and confirmed where it is `Match.BullConfirmed` or `Match.BearConfirmed`.
- `Price` is `Close` price; however, all OHLCV elements are included in `CandleProperties`.
- An intrinsic confirmation signal is provided for this pattern.  There is no basis.
:::

::: stream

```csharp
IReadOnlyList<CandleResult> results = observer.Results;
```

- `observer.Results` holds the results, one for each bar in the `BarHub` cache, in timestamp order.
- Results update as bars arrive, including bars that arrive late or are revised.
- The cache keeps up to 100,000 results by default; set `maxCacheSize` on the `BarHub` to keep fewer.
- The hub supports [persisting and restoring state](/guide/styles/stream/persistence): a snapshot captured from its `BarHub` restores it after a restart, when every other hub in that chain supports snapshots too.
- The first `T` periods will have `Match.None` values since there's not enough data to set the trend.
- The candlestick pattern is indicated on dates where `Match` is `Match.BullSignal` or `Match.BearSignal`, and confirmed where it is `Match.BullConfirmed` or `Match.BearConfirmed`.
- `Price` is `Close` price; however, all OHLCV elements are included in `CandleProperties`.
- An intrinsic confirmation signal is provided for this pattern.  There is no basis.
:::

::: warning 🚩 ⚞ Convergence warning
The trend in the first `T+100` periods will have decreasing magnitude, convergence-related precision errors.  These can change the `Match` of a candle whose body is very near the trend.
:::

### Signals

The same shape is bullish in a downtrend and bearish in an uptrend, so `Match` depends on the trend.  The trend for a candle is the EMA of `Close` price at the prior period.

| `Match` | when |
| ------- | ---- |
| `Match.BullSignal` | The candle has the shape, and the low end of its body is below the trend.  This is the Inverted Hammer. |
| `Match.BearSignal` | The candle has the shape, and the low end of its body is above the trend.  This is the Shooting Star. |
| `Match.BullConfirmed` | The prior candle is a `Match.BullSignal`, and this candle closes higher than it. |
| `Match.BearConfirmed` | The prior candle is a `Match.BearSignal`, and this candle closes lower than it. |
| `Match.None` | Anything else, including the first `T` periods, before the trend has a value. |

A candle that confirms the prior signal and also has the shape itself is a confirmation.  `Match.BullBasis` and `Match.BearBasis` are not used, since the pattern is a single candle and earlier candles only set the trend.

### Other names

- **Inverse hammer** is another form of the same name.
- **Inverted paper umbrella** describes the shape itself.
- **Shooting Star** is the same shape in an uptrend.

<!--@include: ../shared/candle-result.md-->

## Utilities

::: series

- [.Condense()](/utilities/results#condense)
- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.RemoveWarmupPeriods(removePeriods)](/utilities/results#remove-warmup-periods)

:::

::: buffer

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on the list itself, as in `invertedHammerList.Find(lookupDate)`. `.Condense()` returns a new list and leaves `invertedHammerList` unchanged.

Warmup removal is left out. Once the list is full it drops its oldest results, so trimming by position would remove valid values.
:::

::: stream

- [.Find(lookupDate)](/utilities/results#find-by-date)
- [.Condense()](/utilities/results#condense)

Call these on `observer.Results`, as in `observer.Results.Find(lookupDate)`. `.Condense()` returns a new list and leaves the hub's results unchanged.

Warmup removal is left out. Once the cache is full the hub drops its oldest results, so trimming by position would remove valid values.
:::

See [Utilities and helpers](/utilities/) for more information.
