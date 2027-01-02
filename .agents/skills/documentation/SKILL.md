---
name: documentation
description: Author indicator reference pages on the VitePress documentation site — section order, parameter and result tables, warmup wording, per-style (Series, Buffer, Stream) containers, the StockIndicatorChart block, and the entries a new page needs. Use when creating or editing a docs/indicators/*.md page, when an indicator's parameters, results, warmup, chainability, or streaming support changes, or when adding an indicator chart to the site.
---

# Indicator documentation pages

Pages are `docs/indicators/{slug}.md` (kebab-case). Copy a close page, including its standard sentences: `ema.md` for a chainable indicator, `adl.md` for a bar-only one without parameters, `beta.md` for a two-series one. The rules below cover what one example cannot show. The vitepress skill owns `docs/.vitepress/`.

A code change to an indicator updates every section it touches. The parity test project checks parameter and result tables against the source (code-completion skill).

## New page entries

- A sidebar entry in `docs/.vitepress/config.mts`, which also feeds `llms.txt`.
- A `features` card on the category hub page, with its thumbnail in `docs/.vitepress/public/assets/thumbs/indicators/`.
- The "Complete list" in `docs/indicators.md`.

## Style containers

One page serves all three styles. Usage, Response, Chaining, and Utilities go in `::: series`, `::: buffer`, and `::: stream` containers; everything else is shared and must be true for every style.

- Never put a heading inside a style container, so anchors and search match for every style.
- Keep `<StyleSwitch />` after the intro and `<div id="streaming"></div>` before the usage containers, which old links target.
- For an unsupported style, its usage container says so, gives one sentence of architectural reason (`zig-zag.md`), and points to Series; omit its other containers. When only one variant lacks a style, warn inside that container (`renko.md`).

## Sections

- **Intro** — the author when known, what it measures, and the Discuss link.
- **Parameters** — each description names the formula variable, the constraint, and any default. Omit the section when there are none.
- **Historical price bars requirements** (that exact heading, which the guidance server reads) — the minimum count in formula variables, plus a larger recommendation for recursive algorithms, which also get the convergence warning after the Response containers.
- **Response** — drop the warmup bullet when no period is null. Add the snapshot persistence sentence, which says the support is experimental and ends with the `experimental` badge, only when the hub supports snapshots.
- **Chaining** — document only the directions each style supports: input needs `IIncrementFromChain` or a hub factory that takes `IChainProvider<IReusable>`, output needs an `IReusable` result or a `ChainHub`.
- **Utilities** — list `.RemoveWarmupPeriods()` without an argument only when it removes the warmup. Buffer and stream containers leave warmup removal out, because a full list or cache already drops its oldest results.
- **References** (last section) — the publication the formula comes from, with the pages read, then only the points where the indicator contradicts that source or corrects it, and why. Describe the indicator's behavior first in each point, then the source's. Leave out options it adds, variants it lacks, and how it draws lines. The intro does not link here. Cite only a source that was read and that `docs/PRINCIPLES.md` accepts.

A variant with its own result type gets its own page (`sma-analysis.md`).

## Chart block

`<StockIndicatorChart indicator="Ema" />` takes a key of `CHART_INDICATORS` in `theme/chart-indicators.ts`, not the slug.

- Omit the chart when `charts-api.stockindicators.dev` does not serve the indicator; no placeholder.
- After adding a key, run `pnpm run snapshot:charts` from `docs/` and commit the files, or the offline tests fail.
- A multi-line overlay chart is followed by `<ChartKey indicator="…" />`; an oscillator chart has none.
- Add `withOverlay` for an indicator in its own pane; stacked charts put it on the first only. Do not wrap the chart in `<ClientOnly>`.

## Also

- Do not link pages that `srcExclude` leaves out of the build, such as `docs/README.md`.
- Do not add a second chart of the same output at other parameter values, or caveats the code does not require.
- Images go in `docs/.vitepress/public/assets/`, as 832px-wide `webp`.
