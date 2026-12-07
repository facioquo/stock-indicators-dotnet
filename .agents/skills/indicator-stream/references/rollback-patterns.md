# RollbackState patterns

Use this when adding a field that carries state between `ToIndicator` calls, or when a hub test fails Series parity after late arrival, removal, or rebuild.

The base class computes `restoreIndex` as the last `ProviderCache` index before the rollback timestamp (`-1` when none), calls `RollbackState`, then removes later results and replays from `restoreIndex + 1` through `ToIndicator`. Restore state to exactly what it was after processing `ProviderCache[restoreIndex]`, reading only items up to `restoreIndex` and, after a prune, the kept boundary that the skill's *Prune boundary* section describes.

## When to override

| State | Override | Reference |
| ----- | -------- | --------- |
| Window buffer (`CircularDoubleBuffer`, `Queue<double>`) | Yes | `DonchianHub`, `SmaHub` |
| Smoothed average (Wilder, EMA kept in a field) | Yes | `TsiHub`, `RsiHub` |
| Previous-value scalar (`_prevClose`) | Yes | `ChandelierHub` |
| Counter or position tracker | Yes, plus `PruneState` | `EpmaHub` |
| Only reads prior items and results through `ProviderAt` and `ResultAt` | No | `EmaHub`, `GatorHub` |

Prefer reading `ResultAt(i - 1)` inside `ToIndicator` over storing a copy of the previous result; it removes the need for an override, and it reads the kept boundary after a prune.

## Pattern: window buffer

Refill the last `LookbackPeriods` provider values, inclusive of `restoreIndex` (`DonchianHub`, `SmaHub`):

```csharp
protected override void RollbackState(int restoreIndex)
{
    _highBuffer.Clear();
    _lowBuffer.Clear();

    if (restoreIndex < 0)
    {
        return;
    }

    int startIdx = Math.Max(0, restoreIndex + 1 - LookbackPeriods);
    for (int p = startIdx; p <= restoreIndex; p++)
    {
        IBar bar = ProviderCache[p];
        _highBuffer.Add((double)bar.High);
        _lowBuffer.Add((double)bar.Low);
    }
}
```

When later stages smooth computed values, replay the chained windows (`LookbackPeriods + SmoothPeriods + SignalPeriods` back) through the hub's `{Name}State`, setting any carried value from `Cache[p - 1]` before each step; `StochHub` is the reference.

## Pattern: path-dependent smoothing

Wilder and EMA smoothing carry every value since the seed, so a replay that starts a lookback window or more before `restoreIndex` does not reproduce the Series: a TSI replay starting three times its combined periods back still drifts in the fourth decimal. Restore the smoothed state without a full replay where it is available:

1. The result at `restoreIndex` holds every smoothed value the next step reads: read it back from `Cache` (`AtrStopHub` restores its bands; `EmaHub` reads `ResultAt(i - 1)` in `ToIndicator` and needs no override).
2. Otherwise, a snapshot ring holds the state for recent timestamps (`RsiHub`, `AdxHub`, below).
3. Otherwise, reset the hub's `{Name}State` instance and replay from the first bar, since the seed itself averages the first periods (`TsiHub`):

```csharp
protected override void RollbackState(int restoreIndex)
{
    _state.Reset();

    for (int i = 0; i <= restoreIndex; i++)
    {
        _ = _state.Increment(i, ProviderCache[i].Value);
    }
}
```

That replay is O(n). Where near-tail rollbacks are hot, add snapshots in two tiers (`RsiHub`, `AdxHub`):

1. Record a snapshot after each item in `ToIndicator`: `_rollback.Add(item.Timestamp, (_avgGain, _avgLoss));` with `RollbackRing<TState>` (`src/Common/StreamHub/RollbackRing.cs`, 32 entries by default).
2. In `RollbackState`, reset fields, then try the ring. On a miss, replay from the first calculable index to `restoreIndex`.

```csharp
private readonly RollbackRing<(double AvgGain, double AvgLoss)> _rollback = new();

protected override void RollbackState(int restoreIndex)
{
    _avgGain = double.NaN;
    _avgLoss = double.NaN;

    if (restoreIndex < LookbackPeriods)
    {
        return;
    }

    if (_rollback.TryGet(
        ProviderCache[restoreIndex].Timestamp,
        out (double AvgGain, double AvgLoss) snapshot))
    {
        _avgGain = snapshot.AvgGain;
        _avgLoss = snapshot.AvgLoss;
        return;
    }

    // full replay through the same step ToIndicator calls
}
```

The ring makes near-tail rollbacks (live corrections, forming-bar updates) O(1); deeper rollbacks fall back to the O(n) replay. A same-timestamp `Add` replaces the newest snapshot, so repeated forming-bar updates occupy one slot.

## Pattern: previous-value scalar

Read the scalar back from the provider at `restoreIndex` instead of replaying (`ChandelierHub`):

```csharp
_prevClose = restoreIndex >= 0
    ? (double)ProviderCache[restoreIndex].Close
    : double.NaN;
```

## Pattern: position trackers and pruning

`ProviderCache` indexes shift when the cache front is pruned. A hub that tracks absolute positions sets its counters from `restoreIndex` in `RollbackState` (`itemsAdded = restoreIndex + 1`) and accumulates the pruned offset in `PruneState(DateTime)`. `RollbackState` must not reset the pruning offset; `EpmaHub` is the reference.

## Compound hubs

A compound hub replays its own processing over the inner hub's cached results; see [compound hubs](compound-hubs.md#rollbackstate).
