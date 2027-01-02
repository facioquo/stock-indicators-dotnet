---
title: Best practices
description: Choose the right indicator style for how your price data arrives, and check your code for the mistakes that give wrong values without an error.
---

# Best practices

Use this page to choose a style before you write indicator code, and as a checklist when you review it.

## Choose a style by how bars arrive

All three styles return the same values for the same bars, so choose by how your data arrives:

| Your bars | Style | Call |
| --------- | ----- | ---- |
| Are all available up front, as in a backtest, screener, or report | [Batch (Series)](/guide/styles/batch) | `bars.ToRsi(14)` |
| Arrive one at a time, complete, and always in order | [Buffer list](/guide/styles/buffer) | `rsiList.Add(bar)` |
| Can arrive late, be revised, or still be forming | [Stream hub](/guide/styles/stream) | `barHub.Add(bar)` |
| Feed several indicators, or indicators of indicators, from one live source | [Stream hub](/guide/styles/stream) | `barHub.ToEmaHub(20).ToRsiHub(14)` |

Some indicators don't come in every style, and some repaint earlier values. Each [indicator's page](/indicators) says which.

## Review checklist

### Data

- **Bars are in time order, with no duplicates.** Series methods don't check, and most buffer lists check only when you set [`ThrowOnOutOfOrder`](/guide/styles/buffer), so wrong order can give wrong values without an error. Use [`.ToSortedList()`](/utilities/bars#sort-bars) to sort, or [`.Validate()`](/utilities/bars#validate-bar-history) when you don't trust the source.
- **There is more history than the minimum.** Smoothed indicators such as EMA, RSI, and MACD keep converging after their first value. See [how much history you need](/guide/getting-started#how-much-historical-bar-data-do-i-need).
- **Your own bar type implements `IBar`**, so you don't copy bars into another type, and is a `record` or implements `IEquatable<T>`, so stream hubs can detect duplicate bars. See [custom bar classes](/guide/getting-started#using-custom-bar-classes).

### Results

- **Null values are handled.** Values are `null` during warmup, and some indicators return `null` later when a value can't be calculated. Compare with `is not null` or a pattern such as `r.Rsi is > 70`; don't use `.Value` or `!` without a check.
- **Warmup is trimmed only on Series results.** Use [`.RemoveWarmupPeriods()`](/utilities/results#remove-warmup-periods), with an explicit count on chained indicators and wherever the indicator's page doesn't list the form without one. Don't trim a buffer list or hub by position.
- **Results are matched by timestamp** where an indicator can return more or fewer results than bars, such as Renko.

### Live data

- **No Series method runs again for every new bar.** Its cost grows with the history; a buffer list or stream hub adds each bar at a flat cost. See [the comparison](/guide/styles/#bars-that-arrive-one-at-a-time).
- **Hubs and lists are created once** and kept for the life of the feed, not rebuilt for each message.
- **A forming bar goes to a stream hub, not a buffer list.** Adding a bar with the same timestamp to a hub replaces the earlier one; a buffer list would count it as another bar.
- **Signals use closed bars.** A crossover on a bar that is still forming can appear and vanish before it closes.
- **One thread at a time adds bars.** Hubs and lists aren't safe for concurrent use. See [threading](/guide/styles/stream/threading) for locks, feeds, and reading from other threads.
- **The cache size is deliberate.** Hubs and lists keep 100,000 results by default. Set `maxCacheSize` on the `BarHub`, or `MaxListSize` on a list, when you run many symbols. See [cache size](/guide/styles/stream/corrections#cache-size-and-pruning).

### Backtests

- **Decisions use only what was known at the time.** Act on a bar's close no earlier than the next bar.
- **Repainting indicators are not traded on as if final.** Zig Zag and others revise past values as new bars arrive; their pages carry a repaint warning.
- **Values filled in from later bars are not used as if known.** Ichimoku's `ChikouSpan`, DPO, Williams Fractal, and Pivots place a value on a bar that only later bars reveal. Read such a value no earlier than the last bar it depends on.
- **Trading starts after warmup and convergence**, not at the first value that isn't null.

### Tests

- **A test pins the values you rely on.** Calculate a fixed set of your own bars with the Series style and assert the last few results. If your app uses buffer lists or stream hubs, assert that they match Series on the same bars.
