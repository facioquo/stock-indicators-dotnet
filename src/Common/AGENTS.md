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

A root `TradeTickHub` keeps every trade it notifies, in timestamp then arrival order, so a rebuild, prune rollback, or snapshot restore replays to each observer the trades it counted live. It sets `SharesTimestamps`: a prune never splits the items at one timestamp, and a restore accepts repeated timestamps. `RenkoHub` sets it too, and a hub inherits it from its provider unless it merges items by time, as the aggregators do.

## Aggregator hubs

`BarAggregatorHub` and `TradeTickAggregatorHub` quantize bars or ticks into larger periods.

- Both derive from `BarProvider<TIn, IBar>` and take a `BarInterval` or `TimeSpan` plus an optional `fillGaps` flag or a `GapFillMode` (`None`, `ForwardFill`, `Interpolate`).
- They reject `BarInterval.Month`; a custom period uses the `TimeSpan` overload.
- They override `Rebuild(DateTime)` and `RollbackState(int)`: a gap-fill rebuild seeds the replay from the last kept bar, so the replay fills the silent buckets between it and the first replayed input.
- Under a gap mode the hub tracks synthesized runs in a `PruningList`. A rebuild that removes the input a run ends on rewinds to the last real bar before the run, so no trailing gap bars remain. `Interpolate` synthesizes gap bars from the input after them, so a rebuild inside a gap, or one that changes the anchor the gap ends on, rewinds as well.
- A period at or before `PrunedThrough` is never emitted again: its replay from the inputs that remain would be partial, so the hub only tracks it as the current bar. A rebuild from the provider's cache head keeps the execution IDs of ticks before that head, since they are not replayed.

Extend this pattern for a new quantizer instead of writing bespoke bucketing.

## Two-series pairing

`PairHub` (`StreamHub/PairHub.cs`) streams two chain providers as one `PairedValue` series. `PairStager` (`Pairing/PairStager.cs`) is its matching kernel, kept free of hub state so `PairBufferList<TResult>` (`BufferLists/PairBufferList.cs`) can use it without a hub. A two-series buffer list derives from that base and adds one result per matched pair in `AddPair`.

- Pairs match on timestamp only. A timestamp that only one side holds produces no result, never a pair with a neighbor; a late value for it re-pairs through the usual rebuild.
- When both sides share timestamps, as after one `RenkoHub`, the values at a timestamp pair in arrival order, as Series pairs them by position. `PairStager.Append` stages them without dropping any during a rebuild; the next streamed value trims the side by whole timestamps.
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
- An override may read `ProviderCache[0..restoreIndex]` to rebuild state; it never adds, removes, or re-emits results. The one write it may make is a repaint: rewriting a kept row, by indexer, whose published value depended on removed items, since the replay never reaches that row (`IchimokuHub`, `VolatilityStopHub`).
- Every hub with state beyond the cache overrides it.

## Prune boundary

A rollback that reaches the head of a pruned cache needs the history just before it, so a prune lets every hub record what it discards before it is gone (`StreamHub/StreamHub.Boundary.cs`). The members' XML docs state the API; these are the invariants a change must keep:

- A prune notifies observers **before** it removes anything. `PruneCache` and `OnPrune` record this hub's boundary, notify observers, and only then remove their own items, so each hub sees its provider's departing items still in `ProviderCache` during its own `OnPrune`. `PruneState` runs after the hub's own items are removed.
- The provider says how many items it removes (`IPruneSource.PruningCount`), so `ProviderPrunedCount` counts only items that actually left. A hub that keeps its cache when its own provider prunes, such as Renko, notifies no one, since nothing it holds goes away. Only a provider that is not a stream hub is counted by timestamp.
- A rebuild never notifies observers from at or before `PrunedThrough`: nothing there can change, and an observer that keeps results from pruned items could not rebuild them. The exception is a hub that was emptied and given older items: the point then reaches the oldest item held or removed. A hub whose replay can reach items it pruned (Renko's bricks, an aggregator's bars) does not emit them again.
- A replay can add more items than it removed (Renko), so `Rebuild` prunes only after its observers have rebuilt; until then their results would not match the departing items. A hub whose provider is over the limit leaves the prune to that provider, unless it can hold more items than its provider (`CanOutgrowProvider`: Renko and gap-filling aggregators).
- The boundary covers only what was pruned after the hub subscribed. A hub that subscribes to an already pruned provider starts its timeline at the provider's head.
- A snapshot carries the boundary: each hub's record holds `ProviderPrunedCount`, the kept pruned items and results, and the state `WriteBoundaryState` writes, such as `AdvanceBoundary` state or step history kept past the cache head.
- Corrections to bars already pruned stay out of contract: `BarHub` refuses them (`PrunedHistory`).

How a hub uses the boundary is in the indicator-stream skill.

## State snapshots

`StreamHub/StreamHub.Snapshot.cs` captures and restores a whole chain from its root hub, and `StreamHub/ChainSnapshot.cs` owns the byte format. A snapshot holds the root's cached items and one record per subscribed hub: its prune boundary and the results it keeps from before its provider's cache (Renko's bricks). It holds no results or current state. A restore loads the items, applies every record, then rebuilds the chain from the cache head, so every value comes from the same code that streams it. In that rebuild each hub notifies its observers from its own earliest result (`_isRestored`), so a hub after Renko recomputes every result from the bricks.

- `SnapshotIdentity` names the hub's kind and **every constructor parameter**, so two hubs configured differently never share a record. Format it in the invariant culture (`string.Create(CultureInfo.InvariantCulture, ...)`), write an enum by its name and a `DateTime` as its ticks. `Name` is not an identity: it follows the current culture and can leave a parameter out. A hub with an identity joins snapshots; one without keeps its chain from being captured.
- `PairHub`'s identity holds the lineage of its other input, so a two-series hub joins a snapshot only when both inputs descend from the chain's root; a pair across two roots keeps both chains from being captured.
- A hub that overrides `AdvanceBoundary` or keeps step history past the cache head also overrides `WriteBoundaryState` and `ReadBoundaryState`. A hub whose `ToIndicator` reads a result member its JSON leaves out, through `ResultAt`, overrides `WritePrunedResultState` and `ReadPrunedResultState`, since a restore brings back only the JSON. `ReadBoundaryState` decodes and checks everything before it returns the action that applies it, and throws only `InvalidDataException`: read a flag with `SnapshotCodec.ReadFlag`, a counter with `SnapshotCodec.ReadCount`, a window with `SnapshotCodec.ReadWindow`, and reject any other value the hub could never hold. Keep NaN and infinities in `double` state as they were written. A guard test in `StateSnapshot` fails a hub with an identity and an `AdvanceBoundary` override but no `WriteBoundaryState`.
- Fail loudly, never surprise: capture refuses a chain with any hub it could not restore, naming each one, and a chain whose root was emptied and given items from its pruned history, or had an older snapshot restored into it after pruning further, until no hub's kept history is out of time order; `RestoreSnapshot` requires the chain to match the records hub for hub, checking everything before changing anything.
- `ChainRevision` is one `RevisionCounter` per chain: a hub takes its provider's counter when the provider is a hub, and a root makes its own. `PruningList` advances it on every change to its live window (not on clearing an empty one), `MarkPruned` when the boundary moves, and `Subscribe`/`Unsubscribe`/`EndTransmission` when a hub joins or leaves. A new cache or boundary write outside `PruningList` advances it too, or a saver skips a changed chain. `Advance` is a no-op until the first `ChainRevision` read, so the hot path pays no `Interlocked.Increment` for chains nobody saves; keep it that way.
- A change to the envelope layout bumps `ChainSnapshot.CurrentFormatVersion`, and a change to what a hub's `WriteBoundaryState` or `WritePrunedResultState` writes, or to the results the hub computes, bumps its `BoundaryStateVersion`. The rebuild recomputes only the cached span: the hub's record, and those of hubs chained after it, can hold values from before a math change, which a restore would mix with new ones. A restore rejects every other version and never converts an older snapshot.
- A restore checks the whole snapshot before it changes any hub: item counts against the cache limit and the boundary depth while the JSON is walked, before any item is built, except that a hub that shares timestamps can pass its limit when one timestamp fills it, with at most one newer item, which is checked once the items are built; enum members against their defined values; the root's pruned boundary before the first restored item, and each record's kept history before it too, or within the provider's pruned boundary when that lies past it (Renko prunes its bricks past the root head); a hub that can outgrow its provider keeps its pruned results within its own boundary instead; and each record's kept pruned provider items equal to its depth, or to every item pruned when fewer. A rejected restore leaves every hub's cache, boundary, and fault status as they were.
- `ChainPersistence` (`Persistence/`) saves a chain through a caller's `ISnapshotStore`. It never subscribes to the chain, since any hub it added would change what the chain captures, and it never runs on `Add`: a background loop compares `ChainRevision` with the revision it last saved. A stream has one record, keyed by the caller's stream name alone, so persistence never keeps a second key of its own. When hubs changed since the save, it restores the items and every hub that matches, rebuilds the others from the restored items, and names both sides in `AddedHubs` and `RemovedHubs`: a changed indicator must not cost the user the history.
- `StateSnapshotCases` (`tests/Library/Common/StreamHub/`) holds every snapshot-capable hub to this contract, including a record cut short at each point it is decoded from. A new hub adds a test class there, with one `Variants` factory for each constructor parameter and its `BoundaryMembers`.

## BufferList

`BufferList<TResult>` (`BufferLists/BufferList.cs`) is a standalone `IReadOnlyList` for synchronous incremental compute; `MaxListSize` prunes it for long-running use. `IIncrementFromChain` adds `Add(DateTime, double)` and `Add(IReusable)` overloads for chainable single-value indicators; `IIncrementFromBar` adds `Add(IBar)` for indicators that need OHLCV.

## Catalog

`PopulateCatalog()` in `Catalog/Catalog.Listings.cs` registers every listing into the private `_listings` field. Two tests in `tests/Library/Common/Catalog/` pin the result:

- `Catalog.Metrics.Tests.cs` asserts the exact per-style listing counts; update it whenever a listing is added or removed.
- `Catalog.Shape.Tests.cs` compares the catalog against `tests/Library/TestData/catalog/shape.snapshot.txt`; regenerate it with `UPDATE_CATALOG_SHAPE=1` set when listings change deliberately.

## Boundaries

✅ Always override `RollbackState(int)` when a hub keeps state outside its cache

⚠️ Ask before adding a `#pragma warning disable` here. The only one in the streaming framework, `CA1031, RCS1075` around observer notification in `StreamHub/StreamHub.Observable.cs`, is the observer-isolation catch-all; keep `BufferLists/` pragma-free

🚫 Never add or remove `Cache` rows from a subclass except through `AppendCache`, `RemoveRange`, or `RemoveAt`. An indexer write is only for repainting a value no observer chains from, since observers are not told of it. And only a root hub accepts direct `Add`, `RemoveAt`, `RemoveRange`, or `Reinitialize`; subscribed hubs throw

🚫 Never derive from `BaseProvider<T>` beyond `BarHub` and `TradeTickHub`
