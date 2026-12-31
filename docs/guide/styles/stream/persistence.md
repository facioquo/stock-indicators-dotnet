---
title: Persist and restore state
description: Capture a stream chain's state from its bar hub, persist it, and resume streaming after a restart (warm start) without adding the history again
---

# Persist and restore state <Badge type="warning" text="experimental" />

A restarted process normally rebuilds a chain by adding the full bar history again. A snapshot holds what the chain needs to resume instead: the bar hub's cached bars, how far it has pruned, and for each hub subscribed to it, what that hub kept from before its cache. Capture one snapshot from the `BarHub` before you stop, restore it into the same chain after restarting, and keep adding live bars. Every hub recomputes its results from the snapshot as it would have while streaming, so they match a chain that never stopped. For the basics, start with [Stream hubs](/guide/styles/stream).

Persisting state pays off when the history is expensive to fetch again, or when the provider cache has pruned it. When the bars are still in memory, you can add them again instead.

::: warning Experimental
`SupportsSnapshots`, `ChainRevision`, `CaptureSnapshot()`, `RestoreSnapshot()`, `PersistAsync()`, and the persistence types are experimental, so their shape can still change within version 3. Using them is a build error, diagnostic `FQSI0001`, until you suppress it in the project that calls them:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);FQSI0001</NoWarn>
</PropertyGroup>
```

:::

## Check support

A snapshot covers a whole chain, so you capture and restore it from the chain's root: a `BarHub`, or a `TradeTickHub` for a chain that aggregates trade ticks. Check `SupportsSnapshots` on that hub when you build the chain, not when you stop. It returns `false` when any hub in the chain cannot be restored:

- a hub without snapshot support, or a hub chained after one;
- a two-series hub, such as correlation, that reads this chain and another;
- a subclass of `BarHub` or `TradeTickHub`.

On such a chain, `CaptureSnapshot()` throws `NotSupportedException` naming each hub that stands in the way, so a snapshot that could not be restored is never written. An indicator page notes in its stream section when its hub supports persisting state. Observers of your own that are not hubs hold no chain state and are left out.

`CaptureSnapshot()` throws `InvalidOperationException` while the chain holds items from its pruned history out of order. Two things cause that:

- you removed every item from a pruned root hub, a `BarHub` or a `TradeTickHub`, and then added items from its pruned history;
- you restored an older snapshot into a used root hub that had pruned further.

Capture works again once newer items have replaced them. That takes longer when a hub keeps some pruned items, as Ichimoku and Hurst do. A Renko hub keeps its bricks, so its chain can stay refused indefinitely. To save the chain sooner, add the history to a new chain.

## Keep a chain saved

`PersistAsync()` does the saving for you. Give it a store and your name for the stream. It restores the chain when it opens, saves it in the background whenever it changed, and saves it a last time when you dispose it.

```csharp
BarHub barHub = new();
EmaHub emaHub = barHub.ToEmaHub(20);
RsiHub rsiHub = barHub.ToRsiHub(14);

await using ChainPersistence persistence = await barHub.PersistAsync(
    new FileSnapshotStore("snapshots"), "MSFT:1m");

if (persistence.Restored)
{
    // add the source's bars from the newest restored bar on
    DateTime resumeAfter = persistence.ResumeAfter.Value;
    IEnumerable<Bar> bars = await source.GetBarsSince(resumeAfter);

    // with no restored bars, the chain has already counted the bar at the resume point
    barHub.Add(barHub.Results.Count > 0 ? bars : bars.Where(b => b.Timestamp > resumeAfter));
}
else
{
    // nothing saved yet, or persistence.RestoreRejection says why it was refused: add the history
    barHub.Add(await source.GetHistory());
}
```

- **Order.** Build every hub, wait for `PersistAsync()` to complete, then add bars. Opening restores the chain, so it throws `InvalidOperationException` when the chain holds bars, including one added while the store loads.
- **Resume point.** `ResumeAfter` is the newest restored bar. Add the source's bars from it on, that bar included: a bar equal to the cached one changes nothing, and a corrected one replaces it. When the restored bar hub holds no bars, because they were all removed before the save, it is the newest bar the hub pruned: add only the bars after it.
- **Saving.** Every 5 minutes by default (`ChainPersistenceOptions.Interval`, at least 1 second), the saver compares `ChainRevision` with the revision it last saved and captures only when they differ. Adding bars does no extra work: the capture holds the chain's lock only to copy references, and encodes the copy outside it.
- **Size.** Each save writes the whole chain, about 90 bytes per cached bar: about 0.9 MB for 10,000 bars. A shorter interval writes that much more often, and loses less on a crash.
- **Shutdown.** Dispose the `StreamFeed` first, so its queued bars reach the chain, then the persistence. Disposing saves what changed since the last save. `FlushAsync()` saves on demand, such as before a deploy.
- **Loss.** An unplanned stop loses what changed since the last save, about one interval. The restored chain resumes from `ResumeAfter`, and your source fills in the rest.
- **One at a time.** A chain has one open persistence. Opening a second throws until the first is disposed.

### One record per stream

The store keeps one record for each stream name you give, such as the symbol and interval.

### When you change the chain

You can add, remove, or change hubs between runs. Opening persistence restores the bars and every hub that still matches, and tells you what changed:

- `AddedHubs` names the hubs with nothing saved, such as `EMA(21)` where `EMA(20)` was saved, and any hub an indicator builds on, such as the Alligator inside Gator. Each is calculated from the restored bars. A hub whose value builds on its whole history, such as OBV, then starts at the oldest restored bar.
- `RemovedHubs` names the saved hubs your chain no longer has. The next save drops them.

To calculate every hub from your full history instead, delete the record before you open, such as with `FileSnapshotStore.DeleteAsync()`, and add the history.

`RestoreSnapshot()` is stricter: it refuses a snapshot unless every hub matches.

### When something fails

| What happens | Persistence |
| --- | --- |
| Nothing saved for the stream | Starts with the chain empty |
| The saved snapshot cannot be restored, such as from a library version with another snapshot format | Starts with the chain empty, names why in `RestoreRejection`, and replaces the record on the next save |
| The store fails to load | `PersistAsync()` throws, and the chain stays empty |
| A background save fails | Reports it to `ChainPersistenceOptions.SaveFailed`, keeps it in `LastSaveError`, and retries on the next interval; the chain keeps streaming |
| The last save, when disposing, fails | `DisposeAsync()` throws |
| The chain does not support snapshots | `PersistAsync()` throws `NotSupportedException` naming each hub in the way |

### Stores

`FileSnapshotStore` keeps one file per stream in a directory, named for the stream, such as `MSFT_1m-3f2a9c41d0b7.fqhs`. It writes each save to a temporary file and moves it over the old one, so a failed save leaves the previous snapshot readable. For a database or blob storage, implement `ISnapshotStore`: load and save bytes by stream name, replacing a record whole. One process writes a stream's record at a time.

## Capture before stopping

```csharp
byte[] snapshot = barHub.CaptureSnapshot();
```

The capture holds the bar hub's lock, so every hub is taken at the same bar. Before you capture, stop the producers and dispose the hub's `StreamFeed`, which applies the bars still in its queue. A bar written to a feed but not yet applied is not in the snapshot. Resume your source after the newest bar the snapshot holds, so no bar is lost or added twice.

## Capture while streaming

You can also capture while bars arrive, such as on a timer, so a crash loses little. Each capture still takes every hub at the same bar. `ChainRevision` tells you whether the chain changed since your last capture, so you skip a chain that has not:

```csharp
long saved = -1;

// on each tick of your saver
long revision = barHub.ChainRevision;
if (revision != saved)
{
    File.WriteAllBytes("chain.snapshot", barHub.CaptureSnapshot());
    saved = revision;
}
```

Read the revision before you capture, as above. A bar that arrives between the two is then in the snapshot and still counts as a change on your next check, so it is never missed.

The revision advances whenever anything a snapshot holds changes: a bar added, corrected, or removed, a rebuild, a prune, a restore, or a hub subscribing to or leaving the chain. Reading results, checking support, capturing, and a bar equal to the cached one leave it as it is. Every hub in the chain reads the same revision. It is 1 on its first read in each process, so compare it only with values from the same process. A chain counts changes only once something reads its revision, so streaming a chain you never save costs nothing extra.

## Restore after restarting

Build the same chain, then restore it from the bar hub:

```csharp
BarHub barHub = new();
EmaHub emaHub = barHub.ToEmaHub(20);
RsiHub rsiHub = barHub.ToRsiHub(14);

barHub.RestoreSnapshot(snapshot);

// keep streaming
barHub.Add(liveBar);
```

The restore loads the bars, gives each hub its record, then rebuilds every hub from them.

## Restore rules

- **The same chain, hub for hub.** `RestoreSnapshot()` refuses anything else; [`PersistAsync()` restores what matches](#when-you-change-the-chain). Each hub's record is bound to the hub's parameters and to the hubs it is chained after. The chain you restore into must have exactly the hubs the snapshot holds. A hub with no record, such as `EMA(50)` where the snapshot holds `EMA(20)`, or an `EMA(20)` chained after `RSI(14)` where it was chained after the bars, makes `RestoreSnapshot()` reject the snapshot. So does a record with no hub. The exception names each missing and extra hub.
- **Add hubs after restoring.** To add a hub to a restored chain, restore first and then subscribe it. It starts from the restored bars, as a hub that subscribes to an already pruned bar hub does.
- **Fresh hubs.** Restore into newly created hubs. A bar hub that already pruned further than the snapshot keeps its own later boundary and refuses bars the snapshot's hub accepted.
- **Same or larger cache.** A bar hub whose `maxCacheSize` is smaller than the snapshot's bar count throws `InvalidDataException`, so keep the cache size at least as large between deployments.
- **Custom bar types come back as `Bar`.** A snapshot stores each bar as the built-in `Bar`, with the same timestamp, prices, and volume.
- **A rejected snapshot changes nothing.** The chain is checked in full before any hub changes, so every hub keeps the cache, state, and fault status it had.

## Data stream identity

A snapshot identifies the chain, not the data that fed it. It records the root's kind, each hub's indicator and parameters, the hubs it is chained after, and the shape of the cached bars. It does not record the instrument, the bar interval, or the data source.

Keep that identity yourself. Store each snapshot under a key for its stream, such as the symbol, the interval, and the data source, and restore it only into the chain for the same stream. After a restore, the bar hub takes whatever bars you add next as the same stream.

| After a restore, you add | The library |
| --- | --- |
| A bar older than the snapshot's pruned boundary | Rejects it, with `BarRejectionReason.PrunedHistory` |
| A bar at a timestamp the snapshot holds | Takes it as a correction of that bar |
| Bars from another instrument, interval, or source | Takes them as the next bars of the same stream |

A restore itself rejects a snapshot from another kind of root or with bars of another shape. `RestoreSnapshot()` also rejects one for a chain with other hubs or parameters.

## Persist a snapshot

A snapshot is a byte array in a format the library owns. Store it as it is, and pass it back unchanged:

```csharp
File.WriteAllBytes("chain.snapshot", barHub.CaptureSnapshot());
```

```csharp
barHub.RestoreSnapshot(File.ReadAllBytes("chain.snapshot"));
```

Its size grows with the cached bars, not with the number of hubs.

## Compatibility

A snapshot is a versioned format, and it changes only with a new version.

- A restore throws `InvalidDataException` for any version it does not support, and for a chain that does not match the snapshot.
- A snapshot carries a checksum. A restore throws `InvalidDataException` when its bytes changed after it was captured, such as by corruption in storage. The checksum is not a signature, so restore only snapshots from storage you trust.
- A restore also checks each hub's record against what the hub could hold, such as its counters, flags, and how much history it keeps before its cache, and rejects a snapshot with a value no chain could have written.
- A restore never converts an older snapshot to a newer version.
- A snapshot is a cache, not an archive. Keep the source bars you need to rebuild.

::: tip When a snapshot is rejected
Treat it as a cold start: build the chain and add the history again, as you would without a snapshot.
:::

## See also

- [Stream hubs](/guide/styles/stream) for the basics
- [Threading and live feeds](/guide/styles/stream/threading) for feeds and disposing them
- [Corrections and memory](/guide/styles/stream/corrections) for cache sizing, pruning, and `Rebuild()`
