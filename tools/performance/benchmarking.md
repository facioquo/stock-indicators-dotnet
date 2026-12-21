# Performance benchmarking guide

How to run indicator performance benchmarks, compare time between commits, and check allocations against the baselines with [BenchmarkDotNet](https://benchmarkdotnet.org/) in `tools/performance`. For baseline file conventions, see the [baselines README](baselines/README.md).

> [!NOTE]
> This guide covers speed and allocation baselines only. Regression baselines of indicator output values come from the [baseline generator](../baselining/README.md).

## Workflows

Run everything through `perf.sh` from the repository root. Every command but `reset` needs `jq`.

```bash
# Spot check: time one indicator in this checkout against where the branch left main
bash tools/performance/perf.sh spot Ema
bash tools/performance/perf.sh spot Adx Stream        # one style: Series, Buffer, Stream, or All
bash tools/performance/perf.sh spot Stoch --base 3.1.1  # against another commit

# Evaluate: time the cohort in this checkout against the latest release tag, or a ref
bash tools/performance/perf.sh evaluate
bash tools/performance/perf.sh evaluate 3.0.0

# Memory: full suite, compare allocations against the committed baselines
bash tools/performance/perf.sh memory

# Reset: full suite, replace the committed baselines
bash tools/performance/perf.sh reset
bash tools/performance/perf.sh reset --prune          # also delete baseline files no longer in the set
```

`spot` and `evaluate` compare time; `memory` and `reset` run the full suite, over an hour.

## Comparing time

Time is compared only between builds run in the same session, never against a stored result. A stored time records the machine as much as the code: on a laptop, speed shifts by 15% or more within one long run, so a later run against stored numbers reports the machine's drift as a regression or hides a real one.

`perf.sh spot` and `evaluate` call `perf-compare.sh`, which:

- builds each ref in a temporary worktree, where a ref of `.` is this checkout as it stands;
- runs one pass and discards it, since the first pass after the builds runs slow;
- runs the same benchmarks for every ref in alternating rounds, and reports each ref as a ratio to the reference from the same round;
- runs the reference a second time each round as a control, and voids the session (exit code `3`) when the control differs from the reference by more than 5%;
- on Windows, pins itself to the P-cores of an i9-13900H (`--affinity`, default `4095`) and turns processor boost off for the session, then restores it.

Treat a ratio inside the worst control difference the summary reports as noise. Run it directly to compare any commits:

```bash
# each ref against the first, over the default cohort
bash tools/performance/perf-compare.sh 3.1.0 3.1.1 HEAD

# chosen benchmarks, more rounds
bash tools/performance/perf-compare.sh --rounds 3 --filter '*BufferIndicators.EmaList' 3.1.1 .
```

The default cohort is 16 benchmarks across the Series, Buffer, and Stream styles that have existed since v3.0.0. Each ref runs its own copy of the benchmark project, so a benchmark that the reference lacks is left out, a session with nothing to compare fails (exit code `2`), and a change to a benchmark itself shows up as a change in its ratio: Stream benchmarks before #2526 are not comparable with later ones.

Results land in `tools/performance/BenchmarkDotNet.Artifacts/compare/<timestamp>/`: `summary.md`, `results.tsv`, and the build and run logs.

## The baseline set

The baseline set is what `dotnet run -c Release` runs with no arguments, and what `perf.sh reset` and `memory` cover:

| Suite | File | Coverage |
| ----- | ---- | -------- |
| `SeriesIndicators` | `Perf.Series.cs` | every indicator, Series style |
| `BufferIndicators` | `Perf.Buffer.cs` | every indicator, BufferList style |
| `StreamIndicators` | `Perf.Stream.cs` | every indicator, StreamHub style |
| `StreamPrunedIndicators` | `Perf.StreamPruned.cs` | every indicator, StreamHub style, streaming each bar into a provider capped below the bar count, so every bar past the cap prunes |
| `StreamObserver` | `Perf.StreamObserver.cs` | per-tick StreamHub delivery: provider alone, an `OnAdd`-only observer, and EMA/SMA/RSI/MACD hubs |
| `Utility` | `Perf.Utility.cs` | shared conversion and utility hot paths |
| `UtilityNullMath` | `Perf.Utility.NullMath.cs` | null-math helpers |
| `UtilityStdDev` | `Perf.Utility.StdDev.cs` | standard-deviation helper |

Two lists define the set and must stay in sync: the no-argument run in `Program.cs` and `BASELINE_CLASSES` in `perf.sh`.

### Diagnostics (not baselined)

Run these with `--filter` (see [raw runs](#raw-benchmarkdotnet-runs)):

- `StyleComparison` (`Perf.StyleComparison.cs`) — cross-style ratios; overlaps the three per-style suites, so it adds no regression signal.
- `StreamExternal` (`Perf.StreamExternal.cs`) — EMA Series-versus-stream microcheck.
- `StreamCrossover` (`Perf.StreamCrossover.cs`) — cost of one new bar at each history length: re-running Series versus adding to a warm hub. It backs the incremental-arrival guidance in [`docs/guide/styles/index.md`](../../docs/guide/styles/index.md).
- `StyleWallTime` (`Perf.StyleWallTime.cs`) — total time to process a whole dataset in each style, from 10 to 5,000 bars.
- `ManualTestDirect` (`Perf.ManualTestDirect.cs`) — large-N harness for one indicator, below.

## Large-N harness

`ManualTestDirect` runs one indicator at large bar counts without the full suite. Unlike `perf.sh spot`, it compares nothing. Environment variables select the indicator (`PERF_TEST_KEYWORD`, default `sma`; the keywords are the `case` labels in `Perf.ManualTestDirect.cs`), bar count (`PERF_TEST_PERIODS`, default 500,000), and cache cap (`PERF_TEST_CAP`, default the bar count).

```bash
cd tools/performance

# 500k bars of EMA
PERF_TEST_KEYWORD=ema PERF_TEST_PERIODS=500000 dotnet run -c Release -- --filter "Performance.ManualTestDirect*"

# cap below the bar count to exercise steady-state pruning
PERF_TEST_KEYWORD=adl PERF_TEST_PERIODS=500000 PERF_TEST_CAP=100000 dotnet run -c Release -- --filter "Performance.ManualTestDirect*"
```

## Raw BenchmarkDotNet runs

For exploration, not baseline comparison. Always use `-c Release`, and pass BenchmarkDotNet arguments after `--`:

```bash
cd tools/performance

dotnet run -c Release                                   # full baseline suite
dotnet run -c Release -- --filter "*SeriesIndicators*"  # one suite
dotnet run -c Release -- --filter "*.ToEmaBatch"        # one method
dotnet run -c Release -- --list flat                    # list every benchmark
```

Results land in `tools/performance/BenchmarkDotNet.Artifacts/results/`:

- `Performance.*-report-full.json` — machine-readable; the allocation check's input
- `Performance.*-report-github.md` — human-readable tables

## Allocation checks

`perf.sh memory` calls `detect-regressions.sh --metric memory`, which pairs each `*-report-full.json` in the results folder with the same-named file in `baselines/` and compares bytes allocated per operation for each method. It compares only the suites present in the results, so it also works on the results of a filtered raw run.

Allocations measure size cost: a hub benchmark allocates its cache, its internal state, and its results, so a change that grows what a hub keeps shows up here even when its time does not move. Unlike time, allocations do not depend on CPU speed or pinning, so the check compares results from any machine, CI included, against the committed baselines. The script can also compare mean time (`--metric time` or `all`, its default), which is only meaningful for two result sets from one session. Allocation changes under 8 bytes per operation are ignored: they are rounding, since no object is that small. A method whose baseline allocates nothing fails on any larger allocation.

To compare results you already have:

```bash
# allocations of all current results against the baselines
bash tools/performance/detect-regressions.sh --metric memory

# custom threshold, in percent (default: 5% allocations)
bash tools/performance/detect-regressions.sh --metric memory --memory-threshold 2

# one explicit pair; file paths resolve from the current directory
bash tools/performance/detect-regressions.sh \
  --baseline-file tools/performance/baselines/Performance.StreamIndicators-report-full.json \
  --current-file  tools/performance/BenchmarkDotNet.Artifacts/results/Performance.StreamIndicators-report-full.json
```

Exit codes: `0` no regressions, `1` regressions found, `2` usage or I/O error.

## VS Code tasks

- `Perf: Spot check (indicator vs base commit)` — `perf.sh spot`, prompting for indicator and style
- `Perf: Evaluate cohort against latest release` — `perf.sh evaluate`
- `Perf: Check allocations against baselines` — `perf.sh memory`
- `Perf: Reset baselines` — `perf.sh reset`
- `Test: Performance (all)`, `(Series)`, `(Buffer)`, `(Stream)` — raw runs of the full baseline suite or one per-style suite

## CI workflows

Both run on manual dispatch and are informational. CI runners are too noisy to time a change, so no run compares time, and no merge gates on CI results. A `baseline` run compares allocations against the baselines, since they do not depend on the machine. Each run publishes its tables to the job summary and keeps the raw results as an artifact for three days.

- [`test-performance.yml`](../../.github/workflows/test-performance.yml) — pick a `suite`: `baseline` (the full baseline set), `style-comparison`, `style-wall-time`, or `stream-crossover`.
- [`test-performance-manual.yml`](../../.github/workflows/test-performance-manual.yml) — `ManualTestDirect` for one indicator, with inputs for the styles, bar count (`periods`), and `cap`. Its indicator list mirrors the keywords in `Perf.ManualTestDirect.cs`; add a keyword to both. RENKO-ATR, STDEV-CHANNELS, and ZIGZAG have only a Series style, so their Buffer and StreamHub rows report NA.

## Practices

- Use `spot` in the dev loop and report its summary in the pull request; run `evaluate` after changing shared code and before a release.
- Run `reset` only when allocations changed on purpose, and commit the refreshed baselines with the change that shifted them.
