---
name: indicator-buffer
description: Implement BufferList incremental indicators (`{Name}List`, a `BufferList<TResult>` subclass) — increment interface choice, constructor conventions, rolling-buffer helpers, and pruning and `Clear()` state. Use when creating or editing a `src/Indicators/**/{Name}List.cs` file or its `{Name}BufferListTests.cs`, when a BufferList test fails Series parity or pruning, or when a Buffer benchmark shows a list is slow.
---

# BufferList indicator development

A list matches the Series output exactly. References: `EmaList.cs` (chain input) and `AdxList.cs` (bar input). The testing-standards skill owns the tests.

## Increment interface

Follow the Series input type: `IIncrementFromChain` for `IReusable`, `IIncrementFromBar` for `IBar` (both in `src/Common/BufferLists/`). Never add one interface's `Add` overloads to the other kind of list.

- A two-series list derives from `PairBufferList<TResult>` instead, and adds one result per matched pair in `AddPair` (`BetaList.cs`).
- Route every chain overload through `Add(DateTime, double)`, so the calculation exists once.
- Pass `value.Hl2OrValue()` instead of `value.Value` where the Series defaults bars to HL2 (Alligator, Awesome).

## Construction

- The primary constructor calls the Series `Validate(...)`; a chaining constructor delegates with `: this(...) => Add(...)`.
- Constructor-set and derived properties are `{ get; }`: `init` would let an object initializer overwrite a value after validation sized state from it. Only a property meant to change later, such as `MaxListSize`, has a setter, which validates and applies the change.
- Constructors and `To{Name}List()` follow the indicator-series skill's overload rules; the chaining constructor requires all its parameters.
- Append with `AddInternal`, which enforces `MaxListSize`, and revise with `UpdateInternal`.

## Buffers and state

- A window scanned whole on every add belongs in a `RollingWindow<T>`, looped over its `Span` (`CciList`). So does a window averaged only to seed an EMA (`EmaList`), since filling it costs less than a queue. Do not `foreach` a `Queue<T>` on every add; its enumerator is slower.
- A window whose dropped value the step needs can be a `Queue<T>` with `UpdateWithDequeue`. For a value type, `UpdateWithDequeue` returns 0 when nothing was dequeued, so check fullness before the call.
- `Clear()` calls `base.Clear()` and resets every buffer, sum, and cached prior value.
- State the hub also carries lives in one `{Name}State` class with `Increment` and `Reset`, one instance per style (`TsiState`). Stateless step math is a kernel in `{Name}.Utilities.cs`.
- After a NaN input, restart a window by clearing it, not by counting periods since the NaN.
- History kept outside a capacity-bounded window needs a `PruneList()` override, so it shrinks with the list.
