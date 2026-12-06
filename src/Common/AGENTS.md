# Common framework

This folder holds the streaming framework (`StreamHub/`, `BufferLists/`), the catalog (`Catalog/`), core types (`Bars/`, `TradeTicks/`, `Reusable/`), and shared utilities. [README.md](README.md) is the folder overview; this file holds the framework invariants that a change here must preserve.

| Working on | Load |
| ---------- | ---- |
| `StreamHub/`, `Bars/`, `TradeTicks/`, any `{Name}Hub.cs` | indicator-stream skill |
| `BufferLists/`, any `{Name}List.cs` | indicator-buffer skill |
| `Catalog/`, any `{Name}.Catalog.cs` | indicator-catalog skill |

## Self-rooted source hubs

`BarHub` and `TradeTickHub` originate a stream, so they bootstrap their base class with the internal `BaseProvider<T>` sentinel (`StreamHub/Providers/BaseProvider.cs`).

- The sentinel has an empty `Results`, throws on `Subscribe` and `EndTransmission`, and no-ops on `Unsubscribe`.
- Its `Properties` set bit 0 (not an observer) with mask `0b11111110`, so hubs downstream of it still observe.
- It is a stopgap until a dedicated `StreamSource<T>` root exists; do not derive anything else from it.

## Aggregator hubs

`BarAggregatorHub` and `TradeTickAggregatorHub` quantize bars or ticks into larger periods.

- Both derive from `BarProvider<TIn, IBar>` and take a `BarInterval` or `TimeSpan` plus an optional `fillGaps` flag or a `GapFillMode` (`None`, `ForwardFill`, `Interpolate`).
- They reject `BarInterval.Month`; a custom period uses the `TimeSpan` overload.
- They override `Rebuild(DateTime)` and `RollbackState(int)`: a gap-fill rebuild seeds the replay from the last kept bar, so the replay fills the silent buckets between it and the first replayed input.
- Under a gap mode the hub tracks synthesized runs in a `PruningList`. A rebuild that removes the input a run ends on rewinds to the last real bar before the run, so no trailing gap bars remain. `Interpolate` synthesizes gap bars from the input after them, so a rebuild inside a gap, or one that changes the anchor the gap ends on, rewinds as well.

Extend this pattern for a new quantizer instead of writing bespoke bucketing.

## Two-series pairing

`PairHub` (`StreamHub/PairHub.cs`) streams two chain providers as one `PairedValue` series. `PairStager` (`Pairing/PairStager.cs`) is its matching kernel, kept free of hub state so `PairBufferList<TResult>` (`BufferLists/PairBufferList.cs`) can use it without a hub. A two-series buffer list derives from that base and adds one result per matched pair in `AddPair`.

- Pairs match on timestamp only. A timestamp that only one side holds produces no result, never a pair with a neighbor; a late value for it re-pairs through the usual rebuild.
- Matching is exact. Tolerance for clock skew between the two sides (proposed in #1733) is deliberately out of scope.
- The source provider is the hub's `Provider`. A private observer follows the other provider and stages its values in the hub. The constructor copies the other provider's `Snapshot()` once, before taking the hub's lock; after that the hub reads the other provider's cache only inside that provider's own notification.
- Never index the other provider's cache from `ToIndicator`. The original `PairsHub` did, and #1824 removed it because removals, re-adds, and rollbacks could not be kept consistent across the two caches (see #1827).
- The hub's own `PairedValue` cache gives random access to paired history, so a two-series hub whose formula spans a lookback window, as Beta, Correlation, and PRS do, reads pairs from its `ProviderCache` instead of two caches.
- Lock order stays provider first, then hub: each side's notification takes the hub's `CacheLock`, and the hub never takes a provider's lock while holding its own `CacheLock`.
- Both providers must be driven from one thread at a time, as they are when both descend from one `BarHub`, because a rebuild from either side replays the source provider's cache. That includes construction: a correction or removal on the other side between the subscription and the staging of its snapshot is not repaired.
- Each side keeps at most `MaxCacheSize` staged values, oldest dropped first. Upstream prune notifications from the other side do not trim the staged values, so a later rebuild can still pair them.
- `Unsubscribe()` releases the other provider through `ReleaseLinkedProviders()`.

## Thread safety

`StreamHub<TIn, TOut>` (`StreamHub/StreamHub.cs`) holds the private `CacheLock` lock (a `System.Threading.Lock`) for every cache mutation.

- Rebuild, `RemoveAt`, and provider-prune handling notify observers inside `CacheLock`, so nothing is added between a cache change and its notification. Never release the lock before notifying.
- While `Rebuild` replays provider items, `_isRebuilding` forces `Act.Add` in `AppendCache` instead of a recursive rebuild; observer cascading still happens. Never bypass the flag.
- `Results` is a live read-only view of the cache, not a snapshot: enumerating it during a concurrent add throws `InvalidOperationException`. Consumers that iterate while upstream may emit call `Snapshot()`, which copies the cache under the lock.
- `ToIndicator` runs under the lock (via `OnAdd`), so reading `Cache[i - 1]` there is safe.

## `RollbackState(int restoreIndex)` contract

The base computes `restoreIndex` as the last `ProviderCache` index to keep (`IndexGte(timestamp) - 1`, or -1 to reset all state), then calls `RollbackState`.

- It runs **before** the base removes result-cache entries past `restoreIndex` and before the replay re-emits items from `restoreIndex + 1`.
- An override may read `ProviderCache[0..restoreIndex]` to rebuild state; it never re-emits or mutates the result cache.
- Every hub with state beyond the cache overrides it.

## Prune boundary

A provider prunes its oldest items when its cache is full. A rollback that reaches the head of the cache then needs the history just before it, so each hub records what a prune discards before it is gone (`StreamHub/StreamHub.Boundary.cs`).

- A prune notifies observers **before** it removes anything: `PruneCache` and `OnPrune` record the boundary, notify downstream, then remove. Every hub in a chain therefore sees its provider's departing items still in `ProviderCache` during its own `OnPrune`. `PruneState` still runs after the hub's own cache is pruned.
- `ProviderPrunedCount` counts the provider items pruned since the hub subscribed. Test warmup against `i + ProviderPrunedCount`, not `i`, so a replay from the head is not mistaken for warmup.
- `KeepPruneBoundary(depth)` (constructor, before `Reinitialize`) keeps the newest `depth` pruned provider items and results. `ProviderAt(i)` and `ResultAt(i)` read them at negative indices; `HasProviderAt` and `HasResultAt` say whether an index is held. Use the deepest look back `ToIndicator` reads.
- A hub whose `RollbackState` replays from `ProviderCache[0]` overrides `AdvanceBoundary(providerCount)` to fold the departing `ProviderCache[0..providerCount - 1]` into a copy of its state, and replays from that copy instead of its initial state.
- Corrections to bars already pruned stay out of contract: `BarHub` refuses them (`PrunedHistory`).

## State snapshots

`StreamHub/StreamHub.Snapshot.cs` captures and restores a hub's results and state, and `StreamHub/HubSnapshot.cs` owns the byte format. A hub opts in with two overrides.

- `SnapshotState` says how its state is carried. `Derived` is for a hub whose `RollbackState` rebuilds every state field from the caches: after a restore the base calls `RollbackState(Cache.Count - 1)`. `Encoded` is for a hub that cannot, such as one with a rollback ring. It also overrides `CaptureSnapshotState` and `RestoreSnapshotState`, writes a leading state version through `SnapshotCodec`, and decodes all of its state before changing anything.
- `SnapshotIdentity` names the hub's kind and **every constructor parameter**, so two hubs configured differently never share a snapshot. Format it in the invariant culture (`string.Create(CultureInfo.InvariantCulture, ...)`), write an enum by its name and a `DateTime` as its ticks. A hub with a second provider (the `PairHub` family) also adds that provider's lineage. `Name` is not an identity: it follows the current culture and can leave a parameter out.
- A restore expects one result per provider item, at the same timestamp. A hub with another timeline (Renko, the aggregators) overrides `ThrowIfNotAlignedWithProvider`, and cannot be `Derived`, since the rebuild relies on that alignment.
- A change to the envelope layout bumps `HubSnapshot.CurrentFormatVersion`, and a change to an encoded hub's state bumps its state version. A restore rejects every other version and never converts an older snapshot.
- `StateSnapshotCases` (`tests/Library/Common/StreamHub/`) holds every snapshot-capable hub to this contract. A new hub adds a test class there, with one `Variants` factory for each constructor parameter.

## BufferList

`BufferList<TResult>` (`BufferLists/BufferList.cs`) is a standalone `IReadOnlyList` for synchronous incremental compute; `MaxListSize` prunes it for long-running use. `IIncrementFromChain` adds `Add(DateTime, double)` and `Add(IReusable)` overloads for chainable single-value indicators; `IIncrementFromBar` adds `Add(IBar)` for indicators that need OHLCV.

## Catalog

`PopulateCatalog()` in `Catalog/Catalog.Listings.cs` registers every listing into the private `_listings` field. Two tests in `tests/Library/Common/Catalog/` pin the result:

- `Catalog.Metrics.Tests.cs` asserts the exact per-style listing counts; update it whenever a listing is added or removed.
- `Catalog.Shape.Tests.cs` compares the catalog against `tests/Library/TestData/catalog/shape.snapshot.txt`; regenerate it with `UPDATE_CATALOG_SHAPE=1` set when listings change deliberately.

## Boundaries

✅ Always override `RollbackState(int)` when a hub keeps state outside its cache

⚠️ Ask before adding a `#pragma warning disable` here. The only one in the streaming framework, `CA1031, RCS1075` around observer notification in `StreamHub/StreamHub.Observable.cs`, is the observer-isolation catch-all; keep `BufferLists/` pragma-free

🚫 Never mutate `Cache` from a subclass except through `AppendCache`, `RemoveRange`, or `RemoveAt` — and only a root hub accepts direct `Add`, `RemoveAt`, `RemoveRange`, or `Reinitialize`; subscribed hubs throw

🚫 Never derive from `BaseProvider<T>` beyond `BarHub` and `TradeTickHub`
