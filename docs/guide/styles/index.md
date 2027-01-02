---
title: Indicator styles
description: Three distinct indicator styles to support different use cases.
layout: home

hero:
  name: Indicator styles
  tagline: Choose the right one for your use case

features:
  - title: Batch (Series)
    details: Convert full bar collections to indicators, best for once-and-done bulk conversions.
    link: /guide/styles/batch
    linkText: Learn more

  - title: Buffer lists
    details: Standalone incrementing <code>IReadOnlyList</code> results you append to, best for simple self-managed incremental data.
    link: /guide/styles/buffer
    linkText: Learn more

  - title: Stream hubs
    details: Subscription-based hub-observer pattern, best for streaming/live data and advanced architectures.
    link: /guide/styles/stream
    linkText: Learn more
    
---

## Feature comparison

The library provides three distinct indicator styles to support different use cases.

| Feature | [Batch (Series)](/guide/styles/batch) | [Buffer lists](/guide/styles/buffer) | [Stream hubs](/guide/styles/stream) |
| ------- | ------------ | ------------ | ----------- |
| Incrementing | no | yes | yes |
| Batch speed | fastest | faster | fast |
| Scaling | low | moderate | high |
| Class type | static | instance | instance |
| Base interface | `IReadOnlyList` | `IReadOnlyList` (+ `Add`) | `IStreamHub` |
| Complexity | lowest | moderate | highest |
| Chainable | yes | manual | yes |
| Pruning | with utility | auto-preset | auto-preset |
| Healing | no | no | yes |
| Persistence | no | no | yes <Badge type="warning" text="experimental" /> |

Healing: Built-in handling of out-of-order and de-duplication of incoming data.

Persistence: Opt-in [saving and restoring of state](/guide/styles/stream/persistence) (experimental), so a restarted app can resume without adding its full history again.

## Which style to use?

Start with **Batch (Series)** style unless you have a specific need for incremental processing or real-time streaming.

- Use **[Batch](/guide/styles/batch)** when you have a complete historical dataset and need to calculate indicators once. Fastest and simplest.
- Use **[Buffer lists](/guide/styles/buffer)** when bars arrive one at a time and you need incremental processing without the overhead of a full hub infrastructure.
- Use **[Stream hubs](/guide/styles/stream)** when you need coordinated, automatic updates across multiple chained indicators from a live data feed with self-healing.

### Bars that arrive one at a time

Don't re-run a Series method for every new bar. Its cost grows with the history it recalculates, while a stream hub's cost per new bar stays flat. For EMA, SMA, RSI and MACD, the hub is already cheaper once the history passes about 12 to 20 bars, and at 1,000 bars the Series method costs 40 to 110 times as much per bar. To measure it on your own hardware, run the `StreamCrossover` benchmark in `tools/performance`.

## Next steps

See [Best practices](/guide/best-practices) for a checklist to review your code against, and [Getting started](/guide/getting-started) for installation, first steps, and example usage.
