---
name: testing-standards
description: Test conventions for the indicator library — base class and test interface per style, test naming, shared bar fixtures, assertion and precision choices, and regression baselines. Use when creating or editing any file under `tests/Library/`, or when choosing an assertion tolerance.
---

# Testing standards

MSTest with AwesomeAssertions. Base classes and test interfaces are in `tests/Library/TestBase/`; their abstract and interface members are the required test methods.

## Base class per test file

| Test file | Namespace | Base class | Test interfaces |
| --------- | --------- | ---------- | --------------- |
| `{Name}SeriesTests.cs` | `StaticSeries` | `StaticSeriesTestBase` | none |
| `{Name}BufferListTests.cs` | `BufferLists` | `BufferListTestBase` | `ITestChainBufferList` or `ITestBarBufferList`, plus `ITestCustomBufferListCache` when the list keeps history outside a capacity-bounded window |
| `{Name}HubTests.cs` | `StreamHubs` | `StreamHubTestBase` | `ITestChainObserver` (accepts a chain provider) or `ITestBarObserver`, plus `ITestChainProvider` when the hub feeds other hubs |
| `{Name}RegressionTests.cs` | `Regression` | `RegressionTestBase<TResult>` | none |
| `{Name}CatalogTests.cs` | `Catalogging` | `TestBase` | none |

Declare every interface that applies: a hub test with no observer interface fails, but a missing `ITestChainProvider` or BufferList interface compiles and silently skips its tests.

## Conventions

- Name tests `MethodName_StateUnderTest_ExpectedBehavior`.
- Use the static bar sets on `TestBase` (`Bars`, `BadBars`, `Nobars`, and others) instead of loading data.
- Assert style parity with `actuals.IsExactly(expected)`, never a tolerance, `Should().Be()`, or a bare `BeEquivalentTo()`. A parity mismatch is a bug.
- Assert values calculated in `{Name}.Calc.xlsx` with `BeApproximately` and the tightest `Money*` constant the spreadsheet's precision supports.
- Assert a bounded indicator's documented range with `IsBetween`.
- A pruning test compares against the last `MaxCacheSize` results of the full Series run, not a Series run over the cached bars, because warmup differs.
- Prove a value is not null with an assertion (`Should().NotBeNull()` or `Assert.IsNotNull`), never with `!`. Write `null!` only to pass null on purpose and check that the call rejects it.
- Receive `TestContext` through the test class constructor, not a `TestContext` property set to `null!`.
- Cover NaN input for a chain-input indicator with a row in `tests/Library/Common/Reusable/NaNInput.Tests.cs`, not with per-indicator tests.
- `tests/Library/Common/Catalog/Catalog.BadBars.Tests.cs` runs each cataloged indicator, in every style it lists, over the bad bar sets (Renko skips the two with very large prices). It allows no Infinity, and NaN only in `Value`. Add a new kind of bad data as a set there.

## Regression baselines

A regression test carries `[TestClass, TestCategory("Regression")]`, passes `{uiid-lowercase}.standard.json` to the base constructor, and calls each style with the catalog default parameters the baseline is generated from (`EmaRegressionTests`). The `Assert.Inconclusive` overrides in some classes mark unresolved gaps, not a pattern to copy. After an intended calculation change, regenerate the file instead of editing it:

```bash
dotnet run --project tools/baselining -- --indicator {UIID}
```
