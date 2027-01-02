---
name: indicator-series
description: Implement Series-style batch indicators (`To{Name}()` in `{Name}.Series.cs`), the canonical numerical reference every BufferList and StreamHub must match exactly. Owns the full per-indicator file set, result and input interface choice, overload rules, and the completion checklist across all styles. Use when adding a new indicator, creating or editing a `src/Indicators/**/{Name}.Series.cs`, `{Name}Result.cs`, or `{Name}.Utilities.cs` file, or checking whether an indicator is complete.
---

# Series indicator development

Series results are the source of truth. A BufferList or StreamHub that disagrees is wrong unless the Series value is shown wrong against `{Name}.Calc.xlsx` or the reference publication. Implement formulas only from an authoritative publication, and never change an expected value or precision to make a calculation pass.

## File set

An indicator lives in `src/Indicators/{bucket}/{Name}/` with tests in `tests/Library/Indicators/{bucket}/{Name}/`. Copy the file set of a close peer. What the names do not say:

- `{Name}.Utilities.cs` holds `Validate(...)`, any `Increment(...)` kernel shared across styles, and any `RemoveWarmupPeriods()` overload. Add that overload only when values keep converging after the first calculated one (`Ema.Utilities.cs`) or the result is not `IReusable`.
- `{Name}State.cs` is for per-step state the List and Hub both carry (`TsiState`).
- `I{Name}.cs` exposes configuration properties and derived constants, never results.
- `{Name}.Calc.xlsx` holds the manually calculated reference values.

## Result and input types

A result is a `[Serializable]` positional record: `Timestamp` first, nullable values that are `null` during warmup (`EmaResult`).

- One output, or one natural chaining value among several: implement `IReusable`, with a `[JsonIgnore]` computed `Value` returning that property's `.Null2NaN()`.
- No natural chaining value: implement `ISeries`.

Take `IReadOnlyList<IReusable>` when one value per period is enough, and `IReadOnlyList<IBar>` only when the math needs other bar fields. The choice fixes the BufferList increment interface and the StreamHub provider type.

## Implementation rules

- Validate first: `ArgumentNullException.ThrowIfNull(source)`, then `Validate(...)`, throwing `ArgumentOutOfRangeException` with the parameter and value.
- Calculate in `double`, hold incalculable state as `double.NaN`, and apply `.NaN2Null()` only when constructing the result.
- Let NaN input propagate. Guard variable denominators with a ternary, comparing to exactly zero, and choose NaN, 0, or null by mathematical meaning.
- Single pass, O(n). Carry the prior value and warmup state in locals, not by reading back from the results (`Macd.Series.cs`).
- Math the List or Hub repeats goes in one shared kernel or state class, keeping the Series operand order, since parity is exact.
- Filling a preallocated array and copying it to the list is usually fastest, but benchmark against `List<T>.Add()`.

## Overloads and default values

These cover every public method and constructor in all three styles:

1. A new method is one method, with defaults for its optional parameters.
2. A parameter added to a shipped method goes last on a new, longer overload. The old signature stays, with required parameters only, and passes the new value explicitly. Only the longer overload declares optional parameters ([Roslyn guidance](https://github.com/dotnet/roslyn/blob/main/docs/Adding%20Optional%20Parameters%20in%20Public%20API.md)):
   - If the shipped method had optional parameters, the longer overload takes over their defaults and defaults the new one too (`ToStoch`).
   - If it had none, the new parameter is required: a default there is unreachable.
3. A replaced or renamed signature keeps an `[Obsolete]` shim in `src/Obsolete/`, left out of the docs.

An overload that derives the omitted value, computes something different, or offers another form (`ToIchimoku`, `ToVwap`, `ToFractal`) keeps its own shape. `OptionalParametersTests` enforces that no call can bind to two overloads with optional parameters.

## Completion checklist

Series-only indicators skip the List and Hub items.

- [ ] Series, List, and Hub (indicator-buffer and indicator-stream skills).
- [ ] Series tests assert spot values from the spreadsheet; List and Hub tests assert `IsExactly` parity (testing-standards skill).
- [ ] Catalog listings, their registration and shape snapshot, and `{Name}CatalogTests` (indicator-catalog skill).
- [ ] Regression baseline and `{Name}RegressionTests` (testing-standards skill).
- [ ] Benchmarks for each style (performance-testing skill).
- [ ] `docs/indicators/{slug}.md` (documentation skill).
- [ ] `docs/migration/v3.md`, when someone who upgrades needs to change or check their code. Uncommon data or settings go under _Rare cases_; a fix that asks nothing of them goes at most in the change note.
- [ ] A change note in `.changes/` (code-completion skill).
