---
name: performance-testing
description: Benchmark indicators with BenchmarkDotNet in `tools/performance` — add Series, Buffer, Stream, and style-comparison benchmarks, spot-check one indicator against its base commit, compare time between commits in one paired session, check allocations against committed baselines, reset baselines, run the large-N harness, and dispatch the `test-performance` CI workflows. Targets are BufferList ≤ 1.2x and StreamHub ≤ 1.5x the Series time. Use when adding a new indicator, editing a `tools/performance/Perf.*.cs` file, after changing an indicator's hot path, when `perf.sh`, `perf-compare.sh`, or `detect-regressions.sh` reports a regression, before refreshing files in `tools/performance/baselines/`, or when editing a `.github/workflows/test-performance*.yml` file.
---

# Performance testing

Run every benchmark workflow through `tools/performance/perf.sh` from the repository root. `tools/performance/benchmarking.md` is the human-facing guide to the same tooling.

Load [benchmark patterns](references/benchmark-patterns.md) before adding or editing a `[Benchmark]` method or benchmark class.

## Workflows

Every command but `reset` requires `jq`.

```bash
# Spot check: time one indicator in this checkout against where the branch left main (the dev-loop check)
bash tools/performance/perf.sh spot Ema
bash tools/performance/perf.sh spot Adx Stream   # Series | Buffer | Stream | All (default)
bash tools/performance/perf.sh spot Stoch --base 3.1.1

# Evaluate: time the default cohort in this checkout against the latest release tag, or a ref
bash tools/performance/perf.sh evaluate

# Memory: full baseline suite, compare allocations with the baselines (over an hour)
bash tools/performance/perf.sh memory

# Reset: full baseline suite, overwrite tools/performance/baselines/ (over an hour)
bash tools/performance/perf.sh reset
```

- `spot` matches the indicator name as a substring, so `spot Ema` also runs `Dema` and `Tema`.
- VS Code tasks: "Perf: Spot check (indicator vs base commit)", "Perf: Evaluate cohort against latest release", "Perf: Check allocations against baselines", "Perf: Reset baselines".
- `reset --prune` also deletes committed baseline files for suites no longer in the set.

## Comparing time

Compare time only between builds run in one session. `spot` and `evaluate` call `tools/performance/perf-compare.sh <reference> <ref>...`, which builds each ref in a temporary worktree (`.` is this checkout as it stands), alternates them in rounds, and reports each ref as a ratio to the reference from the same round.

- A discarded warm-up pass runs first, and the reference runs twice each round as a control. A control more than 5% from the reference voids the session (exit code `3`); run it again on an idle machine.
- Read a ratio inside the summary's worst control difference as noise. Confirm a suspected regression with `--rounds 3` or more and a narrow `--filter`.
- To find the commit behind a shift, give several refs across the range in one session, then repeat inside the step that moved.
- Each ref runs its own copy of the benchmark project, so benchmarks must exist under the same name at every ref, and a change to a benchmark itself moves its ratio.
- On Windows the script pins to the P-cores (`--affinity`, default `4095` for an i9-13900H) and turns processor boost off for the session. Leave the machine idle while it runs.
- Report the summary table from `BenchmarkDotNet.Artifacts/compare/<timestamp>/summary.md` in the pull request.

## Baseline set

The baseline set is the no-argument `dotnet run -c Release` list in `tools/performance/Program.cs`: `SeriesIndicators`, `BufferIndicators`, `StreamIndicators`, `StreamPrunedIndicators`, `StreamObserver`, `Utility`, `UtilityNullMath`, `UtilityStdDev`. `BASELINE_CLASSES` in `perf.sh` must list the same suites; change both together.

`StyleComparison`, `StyleWallTime`, `StreamCrossover`, `StreamExternal`, and `ManualTestDirect` are diagnostics with no baseline. Run them with a raw filter.

## Raw runs

For exploration only, never for baseline comparison. Run from `tools/performance`:

```bash
dotnet run -c Release -- --filter "*StyleComparison*"   # one suite
dotnet run -c Release -- --filter "*.ToEmaBatch"         # one method

# Large-N harness: PERF_TEST_PERIODS bars (default 500000); PERF_TEST_CAP below it exercises pruning
PERF_TEST_KEYWORD=ema PERF_TEST_PERIODS=500000 dotnet run -c Release -- --filter "Performance.ManualTestDirect*"
PERF_TEST_KEYWORD=adl PERF_TEST_PERIODS=500000 PERF_TEST_CAP=100000 dotnet run -c Release -- --filter "Performance.ManualTestDirect*"
```

`ManualTestDirect` keywords are the `case` labels in `Perf.ManualTestDirect.cs`, one switch per style, except the two-series keywords (BETA, CORR, PRS), which the Buffer style handles before its switch and the StreamHub style handles in `StreamPairs`. A new indicator gets a case in each style it has, and the same keyword in the `indicator` options of `.github/workflows/test-performance-manual.yml`.

Results land in `tools/performance/BenchmarkDotNet.Artifacts/results/` as `Performance.{Suite}-report-full.json` and `-report-github.md`.

## CI workflows

Both run only on manual dispatch and publish their tables to the job summary. Neither compares time; a `baseline` run compares allocations with the baselines.

- `test-performance.yml` — `suite` input: `baseline` (the full baseline set), `style-comparison`, `style-wall-time`, or `stream-crossover`.
- `test-performance-manual.yml` — `ManualTestDirect` for one indicator, with style, `periods`, and `cap` inputs.

A new diagnostic suite gets a `suite` option and a matching `case` arm in `test-performance.yml`. A new baseline suite needs no workflow change.

```bash
gh workflow run test-performance.yml -f suite=style-comparison
gh workflow run test-performance-manual.yml -f indicator=EMA -f periods=500000 -f cap=100000
```

## Allocation checks

`perf.sh memory` calls `detect-regressions.sh --metric memory`, which pairs each `*-report-full.json` result with the same-named baseline and compares bytes allocated per operation for each method. The default threshold is 5%; changes under 8 bytes are rounding and ignored, and any larger allocation in a method whose baseline allocates nothing is a regression. Allocations do not depend on CPU speed, so the check holds for a run from any machine. Run it alone on existing results with `bash tools/performance/detect-regressions.sh --metric memory [--memory-threshold 2]`. Exit codes: `0` no regression, `1` regression found, `2` usage or I/O error.

## Targets

| Style | Target time vs Series |
| ----- | --------------------- |
| BufferList | ≤ 1.2x |
| StreamHub | ≤ 1.5x |

These are optimization targets, not merge gates; current implementations vary by indicator. Measure the ratio with the `StyleComparison` suite. Read current per-indicator timings from `tools/performance/baselines/Performance.SeriesIndicators-report-github.md` and its Buffer and Stream siblings.

## Do not do these

- Do not compare a run's time with the committed baselines or with any earlier run; machine speed drifts by 15% or more between and within runs. Compare commits in one `perf-compare.sh` session.
- Do not report a ratio from a session whose control check failed.
- Do not run `perf.sh reset` except to record an intended change in allocations, and commit the refreshed baselines with that change.
- Do not gate merges on CI timings; the `test-performance*.yml` workflows are manual and informational.
- Do not add LINQ, boxing, or per-period allocations other than the result itself to an indicator's per-period loop.
- Do not put the body of an opt-in check inline in a method every period calls, such as `BufferList.AddInternal`. Test the flag there and call a separate method for the check, so the default path stays small.
- Do not convert a `decimal` price to `double` inside a lookback loop. Convert each bar once, with `ToBarDList` or per-field arrays, before scanning windows.
- Do not vectorize an order-dependent sum with `Vector<T>`: it changes rounding, so the Series stops matching its BufferList and StreamHub bit for bit. Order-independent min and max stay exact but gain under 2x at typical lookbacks once prices are `double`, which does not pay for the harder code.
