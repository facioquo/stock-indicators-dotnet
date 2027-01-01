---
name: indicator-stream
description: Implement StreamHub real-time indicators — base-class choice (ChainHub, BarProvider, StreamHub), constructor conventions, RollbackState overrides, prune boundaries, state snapshots, per-tick cost, and compound hubs. Use when creating or editing a `src/Indicators/**/{Name}Hub.cs` file or its `{Name}HubTests.cs`, when a hub test fails Series parity after late arrival, removal, or pruning, or when a Stream benchmark shows a hub is slow.
---

# StreamHub indicator development

A hub matches the Series result exactly, including after late arrivals, removals, and pruning. Follow `EmaHub`. The framework invariants are in `src/Common/AGENTS.md`, and the testing-standards skill owns the tests.

Load a reference when it applies:

- A new stateful field, or a hub test failing after late arrival or removal → [rollback patterns](references/rollback-patterns.md)
- The hub's input is another hub's output (StochRSI on RSI) → [compound hubs](references/compound-hubs.md)

## Base class

| Output | Base class | Example |
| ------ | ---------- | ------- |
| One chainable value (`IReusable`) | `ChainHub<TIn, TResult>` | `EmaHub`, `AdxHub` |
| Several bands or lines, none chainable | `StreamHub<TIn, TResult>` | `DonchianHub`, `AlligatorHub` |
| A bar (`IBar`) that bar-input hubs consume | `BarProvider<TIn, TResult>` | `HeikinAshiHub` |

A new aggregator follows `BarAggregatorHub`. `BarHub` and `TradeTickHub` originate streams; never add another `BaseProvider<T>` derivation.

## Construction

- An indicator hub's constructor is `internal`; the public entry is a `To{Name}Hub` extension, following the indicator-series skill's overload rules.
- Constructor-set and derived properties are `{ get; }`, and `Name` is set there.
- Call `ValidateCacheSize(warmupPeriods, Name)`, so a too-small `MaxCacheSize` fails at construction.
- Call `Reinitialize()` last: it replays the provider's history through `ToIndicator`, so every field it reads must exist.

## Per-tick cost

`ToIndicator` cost must not grow with history: no Series call, no loop from index 0, no per-tick collection or LINQ allocation. Use the previous result or incremental state; a loop bounded by the lookback is fine.

- A highest or lowest over a window uses `CircularDoubleBuffer`. It is a mutable struct: a `readonly` field silently never fills.
- A window averaged or scanned whole, each tick (`CciHub`) or only to seed an EMA (`TsiState`), uses `RollingWindow<double>`. One whose dropped value the step needs uses a `Queue<double>`.

## Rollback state

Any field carried between `ToIndicator` calls needs a `RollbackState(int restoreIndex)` override. `restoreIndex` is the last `ProviderCache` index to keep, or -1 to reset. The base class then removes and replays later results, so do not detect rebuilds inside `ToIndicator`, add or remove `Cache` rows from `RollbackState`, or write a second copy of the step math there.

A hub that repaints earlier results (`SlopeHub`, `FractalHub`) does it by overriding `OnAdd` to rewrite rows once the new one is cached, and, where a removal changes rows the replay does not reach, repaints them in `Rebuild` (`SlopeHub`) or `RollbackState` (`IchimokuHub`, `VolatilityStopHub`).

## Prune boundary

After the provider prunes, `ProviderCache[0]` is not the first bar the hub saw, yet a rebuild at the head must equal a run fed every bar.

- Read prior items with `ProviderAt(i - k)` and `ResultAt(i - k)`, not the caches, and declare the deepest `k` with `KeepPruneBoundary`. Negative indexes read kept pruned items (`HasProviderAt`, `HasResultAt`).
- Refill a window from `FirstProviderAt(...)` with `ProviderAt`, so it reaches the kept pruned items.
- Test warmup against `i + ProviderPrunedCount`.
- Give a kernel that takes a window (`Sma.Increment`) `ProviderHistory` at `ProviderHistoryIndex(i)`, so it reads across the cache head.
- A replay from `ProviderCache[0]` starts from a state copy that `AdvanceBoundary` advanced through the departing items, and -1 means that copy (`PvoHub`, `TsiHub`).
- After Renko, several provider items share a timestamp (`ProviderSharesTimestamps`), so find an item by its index, never by its timestamp.
- A state that reads back `n` steps of history keeps `n` steps past the cache head instead (`MamaHub`, `HtTrendlineHub`).

## Correction coverage

Add a row for every new hub to `PrunedCorrection.Hubs` in `StreamHub.PrunedCorrection.Tests.cs`; aggregator and source hubs are not rows. Nothing fails when a row is missing, and `SnapshotCoverage` and `AfterRenko` read the same list, so a row's factory takes any `IBarProvider<IBar>`.

## State snapshots

A hub supports snapshots once it overrides `SnapshotIdentity`. The identity selects the record a restore takes, so include the hub kind and every constructor parameter in order, in invariant culture (never `Name`), with enums by name and `DateTime` as ticks.

- A hub with its own boundary state overrides `WriteBoundaryState` and `ReadBoundaryState` (`RsiHub`). State classes with windows write scalars first, then windows through `SnapshotCodec` (`PmoState`).
- Read flags and counters with `SnapshotCodec.ReadFlag` and `ReadCount`, so an impossible value is rejected before the restore changes anything.
- A result member that JSON omits but `ToIndicator` reads back needs `WritePrunedResultState` and `ReadPrunedResultState` (`KeltnerHub`).
- Add the hub to `StateSnapshotCases` with a variant per constructor parameter, remove it from `SnapshotCoverage`'s `Unsupported` list, and add the persistence bullet to its docs page.
