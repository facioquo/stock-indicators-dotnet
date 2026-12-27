---
name: indicator-catalog
description: Write `{Name}.Catalog.cs` listings with `CatalogListingBuilder` — `isRequired`, `isReusable`, and chart pane rules — register them, refresh the catalog shape snapshot, and write `{Name}CatalogTests`. Use when creating or editing a `src/Indicators/**/{Name}.Catalog.cs` file, adding or renaming an indicator parameter or result property, editing `src/Common/Catalog/Catalog.Listings.cs`, or when a test under `tests/Library/Common/Catalog/` fails.
---

# Indicator catalog development

The catalog drives automated execution, code generation, and charting. Follow `Ema.Catalog.cs`: one `CommonListing`, then one listing per style. The tests in `tests/Library/Common/Catalog/` check binding, parameter order, defaults, panes, and numeric bounds against argument validation across every listing, but not display names or categories.

## Listings

- Only style listings call `.WithMethodName(typeof({Name}), ...)`. The method is resolved on that type alone, which keeps it trim- and NativeAOT-safe. IndyMath operators name the operator (`Minus`) in both listings.
- `WithId` sets the UIID, which also names the regression baseline file.
- Pick the `Category` a close peer uses.
- The catalog treats every same-named overload on that class as its own, `[Obsolete]` or not, and a same-named method on another class fails the binding tests. Keep a shim in `src/Obsolete/` as a partial member of the original class, slim, and run the catalog tests when it shares a cataloged name.

## Parameters

- `parameterName` matches the signature exactly, and parameters are an unbroken run in signature order; binding is positional.
- Numeric parameters declare `minimum` and `maximum`. A bound that is valid alone but not with another parameter's default needs a `CrossParameter` entry in `Catalog.ParameterRanges.Tests.cs`.
- `isRequired: false` means omitting the argument applies `defaultValue`, through the signature's default or a shorter overload that forwards it.
- When the shorter overload behaves differently, use `isRequired: false` only with no `defaultValue` (VWAP `startDate`). When it differs from an advertised default (`ToPrs`), use `isRequired: true`; callers reach the shorter form with `WithoutParam(name)`.

## Results and panes

- `dataName` is `nameof(TResult.Property)`.
- `chartPane` is `IndicatorResult.PricePane` for price-level values, a shared pane name for common non-price units, and `null` for non-numeric results.
- Mark `isReusable: true` on the one property `Value` returns; an `ISeries` result marks none. A candlestick listing marks none either: `CandleResult.Value` returns `Price`, which the listing leaves out because it only repeats the candle's close.
- Add `WithPane` only for a chart with a fixed range or conventional levels (RSI 0 to 100, lines at 70 and 30). Match the indicator's `chartConfig` in `docs/.vitepress/public/data/chart-api/indicators.json`.

## Registration and snapshot

Register in `PopulateCatalog()` in `Catalog.Listings.cs`: blocks sorted by ID under a `// {ID} ({Full Name})` comment, ordered Buffer, Series, Stream within a block.

Adding or removing a listing changes the exact counts in `Catalog.Metrics.Tests.cs`. A two-series indicator also goes in `TwoSeriesIndicators` in `Catalog.Executability.Tests.cs`, along with that file's expected count.

A parameter or result change alters `tests/Library/TestData/catalog/shape.snapshot.txt`. Regenerate it, review the diff, then rerun without the variable, since the regeneration run reports Inconclusive:

```bash
UPDATE_CATALOG_SHAPE=1 dotnet test tests/Library/Tests.Indicators.csproj --filter CatalogShapeMatchesSnapshot
```

## Per-indicator test

`{Name}CatalogTests` has one `{Name}{Style}_InCatalog_ReturnsAllVariants()` per style, asserting name, ID, style, category, method, and parameter and result counts (`WmaCatalogTests.cs`).
