# RollbackState patterns

Restore state to what it was after processing `ProviderCache[restoreIndex]`, reading nothing later.

## Choose by state

| State | Restore by | Reference |
| ----- | ---------- | --------- |
| Only prior items and results, read through `ProviderAt` and `ResultAt` | No override. Prefer this to storing a copy of the previous result | `EmaHub` |
| Absolute position | No override: `i + ProviderPrunedCount` | `EpmaHub`, `SlopeHub` |
| Previous provider value | Read it at `restoreIndex` | `ChandelierHub` |
| Window buffer | Clear, then refill the last lookback items through `restoreIndex` | `DonchianHub`, `SmaHub` |
| Chained windows | Replay back the sum of the window lengths through the state class | `StochHub` |
| Wilder or EMA smoothing | See below | |

## Path-dependent smoothing

Smoothed values carry everything since the seed, so replaying from a few lookbacks before `restoreIndex` drifts from Series. In order of preference:

1. Read the values back from the result at `restoreIndex`, when it holds all of them (`AtrStopHub`).
2. Keep per-item snapshots in a `RollbackRing<TState>`, added in `ToIndicator`, for hubs where live corrections near the tail are frequent. A miss falls back to a full replay (`RsiHub`, `AdxHub`).
3. Reset and replay from the first item, since the seed averages the first periods (`TsiHub`).
