---
name: indicator-buffer
description: Implement BufferList incremental indicators (`{Name}List`, a `BufferList<TResult>` subclass) — increment interface choice, constructor and `To{Name}List()` conventions, rolling-buffer helpers, pruning and `Clear()` state, and the BufferList test interfaces. Use when creating or editing a `src/Indicators/**/{Name}List.cs` file or its `{Name}BufferListTests.cs`, when a BufferList test fails Series parity or pruning, or when a Buffer benchmark shows a list is slow.
---

# BufferList indicator development

A BufferList must produce results identical to the Series output for the same input. The indicator-series skill owns the full per-indicator file set and completion checklist; this skill covers only the `{Name}List.cs` file and its tests.

## Increment interface

Pick the interface from the Series input type. Both are `internal` and live in `src/Common/BufferLists/`.

| Series input | Interface | `Add` overloads to implement |
| ------------ | --------- | ---------------------------- |
| `IReadOnlyList<IReusable>` | `IIncrementFromChain` | `Add(DateTime timestamp, double value)`, `Add(IReusable value)`, `Add(IReadOnlyList<IReusable> values)` |
| `IReadOnlyList<IBar>` | `IIncrementFromBar` | `Add(IBar bar)`, `Add(IReadOnlyList<IBar> bars)` |

- Route every chain overload through `Add(DateTime, double)` so the calculation exists once.
- Pass `value.Value` from the `IReusable` overloads, or `value.Hl2OrValue()` where the Series defaults bars to HL2 (Alligator and Awesome, for example).
- An `IIncrementFromBar` list has no `IReusable` overloads. It accepts bars and any result that is an `IBar` (such as `HeikinAshiResult`, a `Bar` record), but never an arbitrary `IReusable` result.

## Class shape

`src/Indicators/e-j/Ema/EmaList.cs` (chain) and `src/Indicators/a-b/Adx/AdxList.cs` (bar) are the reference implementations.

```csharp
public class EmaList : BufferList<EmaResult>, IIncrementFromChain, IEma
{
    private readonly Queue<double> _buffer;

    public EmaList(int lookbackPeriods)
    {
        Ema.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        _buffer = new Queue<double>(lookbackPeriods);
        Name = $"EMA({lookbackPeriods})";
    }

    public EmaList(int lookbackPeriods, IReadOnlyList<IReusable> values)
        : this(lookbackPeriods) => Add(values);
}

public static partial class Ema
{
    public static EmaList ToEmaList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods)
        => new(lookbackPeriods) { source };
}
```

- The primary constructor validates with the Series `Validate(...)`, stores parameters as `I{Name}` properties, allocates buffers, and sets `Name`.
- Declare every constructor-set property, and every value derived from one such as `K`, as `{ get; }`, on the list and in `I{Name}`. An `init` accessor lets an object initializer overwrite a value after the constructor validated it and sized state from it. Only a property meant to change after construction, such as `MaxListSize`, has a setter, and that setter validates and applies the change.
- The chaining constructor takes `IReadOnlyList<IReusable>` or `IReadOnlyList<IBar>` to match the interface and delegates with `: this(...) => Add(...)`.
- The `To{Name}List()` extension sits in the same file and uses a collection initializer.
- Constructors and `To{Name}List()` overloads follow the overload and default value rules in the indicator-series skill: of the overloads a call can bind to, only one declares optional parameters, a parameter added to a signature that had no optional parameters is required, and the chaining constructor requires all of them.
- Append results with `AddInternal(...)`, which also enforces `MaxListSize`; revise an earlier result with `UpdateInternal(index, ...)`.

## Buffers and state

- When the step scans the whole window on every add (a sum, a mean deviation, a high or low), hold it in a `RollingWindow<T>` (`src/Common/BufferLists/RollingWindow.cs`): `Add(value)` drops the oldest value once full, and `Span` is the window, oldest first, to loop over by index. `CciList` and `StochState` are the references.
- When the step only adds and removes at the ends, roll a `Queue<T>` with `_buffer.Update(capacity, value)` from `BufferListUtilities`. Do not walk a `Queue<T>` with `foreach` on every add: its enumerator is slower than a loop over a span.
- Use `_buffer.UpdateWithDequeue(capacity, value)` to maintain a running sum. For a value-type `T` it returns `default(T)` (0), not `null`, when nothing was dequeued, so gate the subtraction on whether the buffer was full before the call.
- Override `Clear()` to call `base.Clear()` and reset every buffer, running sum, and cached prior value.
- When the hub carries the same per-step state, keep it in one internal `{Name}State` class with `Increment` and `Reset` that both styles use, each through its own instance (`TsiState`). `Add(DateTime, double)` calls `Increment(TotalCount, value)`, and `Clear()` calls `Reset()`. A step with no carried state is a static `Increment` kernel in `{Name}.Utilities.cs` instead (`RocWb.Increment`).
- After a NaN input, restart a window by clearing it, never by counting periods since the NaN.
- When the list keeps history outside a capacity-bounded window (a `List<T>` cache, for example), override `PruneList()` so that history shrinks with the list.

## State snapshots

A list joins snapshots with two changes; the contract is in `src/Common/AGENTS.md`:

- Make the class `partial`, and add a `{Name}List.Snapshot.cs` part that holds `[ListSnapshot]` and the `SnapshotIdentity` override: the list's kind and every constructor parameter, in the invariant culture, as a hub's identity does. The source generator in `src/Generators/` then writes the rest: state from every field, configuration from every read-only value, and results by column. Never write a list's snapshot code by hand.
- Use a regular constructor and fields, never a primary constructor, whose captured parameters no snapshot could save.
- A read-only value is compared bit for bit on restore. Keep one derived from a parameter exact (`2d / (n + 1)`), or compute it in the constructor from `Math.Exp`, `Pow` or `Log` only knowing a snapshot from another platform may then be refused.

Give each `Queue` field `[SnapshotWindow(nameof(...))]` naming the int member that bounds it, so a restore rejects a larger window. A field or result member the generator cannot write is a compile error (`FQSG001` to `FQSG006`); extend the generator rather than working around it. Add the list to `tests/Library/Common/BufferLists/BufferList.StateSnapshot.Tests.cs` with one `Variants` factory per constructor parameter, and add the buffer bullet that the documentation skill gives.

## Tests

`{Name}BufferListTests` inherits `BufferListTestBase` and implements `ITestChainBufferList` for `IIncrementFromChain` or `ITestBarBufferList` for `IIncrementFromBar`, plus `ITestCustomBufferListCache` for a custom cache. Every test that produces results asserts `IsExactly` against the Series output. The testing-standards skill lists the required methods.

## Do not do these

- Do not add `Add(IBar)` overloads to an `IIncrementFromChain` list or `Add(IReusable)` overloads to an `IIncrementFromBar` list.
- Do not reimplement the Series formula differently; reuse its `Increment(...)` kernel where one exists.
- Do not keep a private copy of step math the hub also holds; share it through `{Name}State` or a kernel.
- Do not grow an internal collection without bound; every buffer is capacity-limited or pruned with the list.
