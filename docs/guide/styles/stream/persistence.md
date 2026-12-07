---
title: Persist and restore state
description: Capture a stream hub's state, persist it, and resume streaming after a restart (warm start) without replaying history
---

# Persist and restore state

A restarted process normally rebuilds each hub by adding the full bar history again. A snapshot holds what a hub needs to resume instead: its results, its internal state, how far it has pruned and the history it kept from before its cache, and what it was computed from. Capture snapshots before you stop, restore them into new hubs, and keep adding live bars. The results match a chain that never stopped. For the basics, start with [Stream hubs](/guide/styles/stream).

Persisting state pays off when the history is expensive to fetch again, or when the provider cache has pruned it. When the bars are still in memory, you can add them again instead.

::: warning Experimental
`SupportsSnapshots`, `CaptureSnapshot()`, and `RestoreSnapshot()` are experimental, so their shape can still change within version 3. Using them is a build error, diagnostic `FQSI0001`, until you suppress it in the project that calls them:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);FQSI0001</NoWarn>
</PropertyGroup>
```

:::

## Check support

Not every hub supports snapshots. Check `SupportsSnapshots` before capturing: on a hub that returns `false`, `CaptureSnapshot()` and `RestoreSnapshot()` throw `NotSupportedException`, and the hub is rebuilt from history as before. An indicator page notes in its stream section when its hub supports persisting state.

A snapshot is bound to every hub before it in the chain, so a hub chained after one that does not support snapshots returns `false` too, even when its own indicator supports them. A subclass of `BarHub` and a hub whose provider is not a hub return `false` as well.

## Capture before stopping

```csharp
byte[] barSnapshot = barHub.CaptureSnapshot();
byte[] emaSnapshot = emaHub.CaptureSnapshot();
```

::: warning Capture the whole chain at one point
Every snapshot in a chain must describe the same bars, so nothing may change the chain between the first capture and the last:

- Stop the producers, then dispose the hub's `StreamFeed`, which applies the bars still in its queue. A bar written to a feed but not yet applied is in no snapshot.
- Capture each hub in the chain, one after another, with no bar added, revised, or removed in between.
- Resume your source after the newest bar the snapshots hold, so no bar is lost or added twice.

:::

## Restore after restarting

Build the same chain, then restore each hub:

```csharp
BarHub barHub = new();
EmaHub emaHub = barHub.ToEmaHub(20);

barHub.RestoreSnapshot(barSnapshot);
emaHub.RestoreSnapshot(emaSnapshot);

// keep streaming
barHub.Add(liveBar);
```

::: warning Restore from the root hub outward
Restore the `BarHub` first, then each hub subscribed to it, then theirs. A subscribed hub checks that its results line up with its provider's bars, one for one, and throws `InvalidDataException` when they do not.
:::

## Restore rules

- **Same hub, same settings, same chain.** A snapshot is bound to the hub's parameters and to the hubs it is chained after. A snapshot from `EMA(20)` of the bars restores neither into `EMA(50)` nor into an `EMA(20)` chained after `RSI(14)`; both throw `InvalidDataException`.
- **Fresh hubs.** Restore into newly created hubs. A hub that already pruned further than the snapshot keeps its own later boundary and refuses bars the snapshot's hub accepted.
- **Same or larger cache.** A hub whose `maxCacheSize` is smaller than the snapshot's result count throws `InvalidDataException`, so keep the cache size at least as large between deployments.
- **Subscribers are not notified.** A restore replaces the hub's cache silently. A subscribed hub that does not support snapshots keeps its old results; call its `Rebuild()` after its provider is restored.
- **Custom bar types come back as `Bar`.** A `BarHub` snapshot stores each bar as the built-in `Bar`, with the same timestamp, prices, and volume.
- **A rejected snapshot changes nothing.** The hub keeps the cache and state it had.

## Persist a snapshot

A snapshot is a byte array in a format the library owns. Store it as it is, and pass it back unchanged:

```csharp
File.WriteAllBytes("ema.snapshot", emaHub.CaptureSnapshot());
```

```csharp
emaHub.RestoreSnapshot(File.ReadAllBytes("ema.snapshot"));
```

## Compatibility

A snapshot is a versioned format, and it changes only with a new version.

- A restore throws `InvalidDataException` for any version it does not support, and for a snapshot taken from a hub with other parameters, after other hubs, or with results of another shape.
- A snapshot carries a checksum. A restore throws `InvalidDataException` when its bytes changed after it was captured, such as by corruption in storage. The checksum is not a signature, so restore only snapshots from storage you trust.
- A restore never converts an older snapshot to a newer version.
- A snapshot is a cache, not an archive. Keep the source bars you need to rebuild.

::: tip When a snapshot is rejected
Treat it as a cold start: build the chain and add the history again, as you would without a snapshot.
:::

## See also

- [Stream hubs](/guide/styles/stream) for the basics
- [Threading and live feeds](/guide/styles/stream/threading) for feeds and disposing them
- [Corrections and memory](/guide/styles/stream/corrections) for cache sizing, pruning, and `Rebuild()`
