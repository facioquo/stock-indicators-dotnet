# RollbackState patterns

Restore state to what it was after processing `ProviderCache[restoreIndex]`, reading nothing later. After a prune, start from the boundary state, never from a reset: the items that seeded it are gone.

## Choose by state

| State | Restore by | Example |
| ----- | ---------- | ------- |
| Only prior items and results, read through `ProviderAt` and `ResultAt` | No override. Prefer this to storing a copy of the previous result | [EmaHub](../../../../src/Indicators/e-j/Ema/EmaHub.cs) |
| Absolute position | `i + ProviderPrunedCount`, with no override for the position itself | [EpmaHub](../../../../src/Indicators/e-j/Epma/EpmaHub.cs) |
| Window buffer | Clear, then refill from `FirstProviderAt(restoreIndex + 1 - lookback)` through `restoreIndex` | [DonchianHub](../../../../src/Indicators/c-d/Donchian/DonchianHub.cs), [SmaHub](../../../../src/Indicators/r-s/Sma/SmaHub.cs) |
| Chained windows | Replay the summed window depth through `ProviderAt` | [StochRsiHub](../../../../src/Indicators/r-s/StochRsi/StochRsiHub.cs) |
| Window plus a smoothed value | Refill the window, then replay the value from the boundary | [ChandelierHub](../../../../src/Indicators/c-d/Chandelier/ChandelierHub.cs) |
| Wilder or EMA smoothing | See below | |

## Path-dependent smoothing

Smoothed values carry everything since the seed, so replaying a few lookbacks drifts from Series.

- When the result at `restoreIndex` holds every smoothed value, read them back from it: [TemaHub](../../../../src/Indicators/t-z/Tema/TemaHub.cs).
- Otherwise, copy the state `AdvanceBoundary` maintains and replay the cache through `restoreIndex`: [TsiHub](../../../../src/Indicators/t-z/Tsi/TsiHub.cs).
- Where live corrections near the tail are frequent, try a `RollbackRing<TState>` snapshot first and fall back to the boundary replay: [RsiHub](../../../../src/Indicators/r-s/Rsi/RsiHub.cs).
