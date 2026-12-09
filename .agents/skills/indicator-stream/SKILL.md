---
name: indicator-stream
description: Implement StreamHub real-time indicators — base-class choice (ChainHub, BarProvider, StreamHub), constructor and ToIndicator conventions, RollbackState overrides, per-tick performance rules, compound hubs, and the stream-specific test interfaces. Use when creating or editing a src/Indicators/**/{Name}Hub.cs file or its {Name}HubTests.cs, when a hub test fails Series parity after late arrival, removal, or pruning, or when a Stream benchmark shows a hub is slow.
---

# StreamHub indicator development

A hub computes one result per provider item, incrementally, and must match the Series result exactly — including after late arrivals, removals, and pruning. The indicator-series skill owns the full per-indicator file set and completion checklist; this skill covers only the hub.

Load the reference that matches the moment:

- Choosing a base class, or the hub is not one-result-per-input (aggregator, Renko-style) → [provider selection](references/provider-selection.md)
- Adding any stateful field, or a hub test fails after late arrival or removal → [rollback patterns](references/rollback-patterns.md)
- Writing `ToIndicator`, or a Stream benchmark is slow → [performance patterns](references/performance-patterns.md)
- The hub needs another hub's output as input (StochRSI on RSI, Gator on Alligator) → [compound hubs](references/compound-hubs.md)

## Choose a base class

| Input | Output | Base class | Example |
| ----- | ------ | ---------- | ------- |
| Single value | Chainable (`IReusable`) | `ChainHub<IReusable, TResult>` | `EmaHub`, `RsiHub` |
| OHLCV bar | Chainable (`IReusable`) | `ChainHub<IBar, TResult>` | `AdxHub`, `AtrHub` |
| OHLCV bar | Multi-value, not chainable | `StreamHub<IBar, TResult>` | `DonchianHub`, `KeltnerHub` |
| Single value | Multi-value, not chainable | `StreamHub<IReusable, TResult>` | `AlligatorHub` |
| OHLCV bar | Bar (`IBar`) | `BarProvider<IBar, TResult>` | `HeikinAshiHub`, `RenkoHub` |

`ChainHub` requires `TResult : IReusable`; `BarProvider` requires `TResult : IBar`. Only those two can feed general downstream hubs; a compound hub typed to a specific result, such as `GatorHub : StreamHub<AlligatorResult, GatorResult>`, can also consume a `StreamHub` output.

## Hub shape

Follow `EmaHub` (`src/Indicators/e-j/Ema/EmaHub.cs`):

```csharp
public class EmaHub
    : ChainHub<IReusable, EmaResult>, IEma
{
    internal EmaHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Ema.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        K = 2d / (lookbackPeriods + 1);
        Name = $"EMA({lookbackPeriods})";

        ValidateCacheSize(lookbackPeriods, Name);
        KeepPruneBoundary(Math.Max(1, lookbackPeriods - 1));
        Reinitialize();
    }

    protected override (EmaResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);
        // compute from item, ResultAt(i - 1), and incremental state
        // ...
        return (result, i);
    }
}
```

- The constructor is `internal`; the public entry point is a `To{Name}Hub(this IChainProvider<IReusable> …)` or `(this IBarProvider<IBar> …)` extension in the indicator's static partial class. IndyMath hubs are the exception: they reuse the Series operator name, such as `Minus(this IChainProvider<IReusable> …)`.
- `To{Name}Hub()` overloads follow the overload and default value rules in the indicator-series skill.
- Initialize every field `ToIndicator` reads before calling `Reinitialize()`, and call it last: it replays the provider's existing history through `ToIndicator`.
- Declare every constructor-set property, and every value derived from one such as `K`, as `{ get; }`, on the hub and in `I{Name}`; the constructor is the only way to set configuration.
- Set `Name` in the constructor; the base `ToString()` returns it and the hub test asserts it.
- Call `ValidateCacheSize(warmupPeriods, Name)` with the indicator's warmup length so a too-small `MaxCacheSize` fails at construction.

## Per-tick cost

`ToIndicator` runs once per provider item. Its cost must not grow with history length: read `Cache[i - 1]` or keep incremental state, never re-run a Series method or loop back to index 0. A scan bounded by the lookback window is acceptable. The performance-testing skill owns the overhead targets and benchmark authoring.

## Rollback state

Any field that carries state between `ToIndicator` calls (buffers, running sums, smoothed averages, previous values) needs a `RollbackState(int restoreIndex)` override. `restoreIndex` is the last `ProviderCache` index to keep, or `-1` to reset everything; rebuild state as if items `[0..restoreIndex]` had just been processed. The base class owns the call order and locking (documented in `src/Common/AGENTS.md`).

```csharp
protected override void RollbackState(int restoreIndex)
{
    _window.Clear();
    if (restoreIndex < 0) { return; }

    int startIdx = Math.Max(0, restoreIndex + 1 - LookbackPeriods);
    for (int p = startIdx; p <= restoreIndex; p++)
    {
        _window.Add(ProviderCache[p].Value);
    }
}
```

When the hub and the list use the same `{Name}State` class (`TsiHub`), each holds its own instance; what they share is the step code, so the math exists once. How far back `RollbackState` must replay through that step depends on the state; the [rollback patterns](references/rollback-patterns.md) reference covers each case.

A hub whose `ToIndicator` reads only prior items and results, through `ProviderAt` and `ResultAt` (like `EmaHub`), needs no override.

## Prune boundary

Once the provider prunes, `ProviderCache[0]` is no longer the first bar the hub saw. A rollback to the head must still rebuild the results a hub fed every bar in order would hold. The framework keeps what the hub needs (invariants in `src/Common/AGENTS.md`); the hub reads it:

- Read prior items with `ProviderAt(i - k)` and `ResultAt(i - k)` instead of indexing the caches, and call `KeepPruneBoundary(depth)` in the constructor with the deepest `k` that `ToIndicator` reads. A negative index reads the kept pruned items; `HasProviderAt` and `HasResultAt` say whether one is held.
- Test warmup against `i + ProviderPrunedCount`, the position in the hub's whole timeline, not against the cache index `i`.
- Pass a window to a kernel that takes an `IReadOnlyList` (`Sma.Increment`, `Atr.Increment`) as `ProviderHistory` at `ProviderHistoryIndex(i)`, never as `ProviderCache` at `i`, so the kernel reads across the cache head.
- A `RollbackState` that replays from `ProviderCache[0]` starts from a copy of its state that `AdvanceBoundary(providerCount)` advanced through each departing `ProviderCache[0..providerCount - 1]`, not from its initial state. `restoreIndex` -1 then means that copy. Give the `{Name}State` class a `CopyFrom(other)` for it (`PvoHub`, `TsiHub`).
- A state that keeps a history of steps and reads `n` of them back (`MamaHub` 6, `HtTrendlineHub` 50) keeps `n` steps past the cache head instead of a copy: `PruneState` keeps the last `Cache.Count + n` steps, and `RollbackState` keeps the first `_state.Count - Cache.Count + restoreIndex + 1` instead of replaying.

## State snapshots

A chain snapshot holds the root's bars and each hub's prune boundary, and a restore rebuilds every hub from them; the contract is in `src/Common/AGENTS.md`. A hub joins once it overrides `SnapshotIdentity`, and its identity decides which record it takes, so get it complete:

- the hub's kind and every constructor parameter, in the constructor's order;
- formatted in the invariant culture, never through `Name`, which follows the current culture and can leave a parameter out;
- an enum by its name, a `DateTime` as its ticks.

The record carries the prune boundary the base keeps. A hub with its own boundary state, from `AdvanceBoundary` or kept step history, also overrides `WriteBoundaryState` and `ReadBoundaryState` for that state alone (`RsiHub`, `ParabolicSarHub`). A state class with windows gets its own `Write` and `Read` (`PmoState`), writing scalars first and each window through `SnapshotCodec.WriteWindow`, whose `ReadWindow` rejects a count above the window's capacity. Read flags with `SnapshotCodec.ReadFlag` and counters with `SnapshotCodec.ReadCount`, never `ReadBoolean` or a bare `ReadInt32`, so a value the hub could never hold is rejected before the restore changes anything. Its current state and rollback ring need nothing: the rebuild recreates them. A hub whose `ToIndicator` reads a result member that the result's JSON leaves out, through `ResultAt`, overrides `WritePrunedResultState` and `ReadPrunedResultState` to carry it (`KeltnerHub`'s ATR).

Add the hub's class to `StateSnapshotCases` with one `Variants` factory for each constructor parameter, and its `BoundaryMembers` in the order `WriteBoundaryState` writes them; it fails when two variants share an identity. Take the hub out of the `Unsupported` list in `SnapshotCoverage`, which restores every prune-harness row from real snapshot bytes. On each covered indicator page, add the stream bullet that the documentation skill gives.

## Tests

`{Name}HubTests` inherits `StreamHubTestBase`. Pick the observer interface by input type — `ITestChainObserver` for `IReusable` input, `ITestBarObserver` for `IBar` input — and add `ITestChainProvider` when the hub derives from `ChainHub` or `BarProvider`. The testing-standards skill owns the required methods and assertion patterns.

## Hub-specific completion items

- `src/Indicators/{range}/{Name}/{Name}Hub.cs` holds the hub class and its `To{Name}Hub` extension.
- Every stateful field is restored by `RollbackState`, and absolute positions come from `i + ProviderPrunedCount`.
- A correction at the head of a pruned cache rebuilds exactly, per [Prune boundary](#prune-boundary).
- `tests/Library/Indicators/{range}/{Name}/{Name}HubTests.cs` passes, including late-arrival, removal, and pruning parity.
- `tools/performance/Perf.Stream.cs` and `Perf.StreamPruned.cs` have a benchmark for the hub.

## Do not do these

- Do not recompute history inside `ToIndicator` (calling `.To{Name}()` on a subset, or looping from index 0). It turns streaming into O(n²).
- Do not detect rebuilds inside `ToIndicator` (for example by comparing `i` to a last-processed index). The base class calls `RollbackState` for every rollback.
- Do not re-emit results or touch `Cache` from `RollbackState`. The base class removes and replays results after it returns.
- Do not write a second copy of the `ToIndicator` math in `RollbackState`. Replay through the shared step, or refill the window.
- Do not create a hub inside `ToIndicator`. Construct any internal hub once, in the constructor.
- Do not store a `CircularDoubleBuffer` in a `readonly` field. It is a mutable struct, so `Add` on a readonly field mutates a copy and the window never fills.
- Do not call `Add`, `RemoveAt`, `RemoveRange`, or a second `Reinitialize` on a subscribed hub. They throw on non-root hubs; drive changes through the root `BarHub` or `TradeTickHub`.
