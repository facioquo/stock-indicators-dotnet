---
name: performance-testing
description: Benchmark indicators with BenchmarkDotNet in `tools/performance` — add benchmarks, spot-check an indicator against its base commit, compare time between commits, check allocations against committed baselines, and dispatch the `test-performance` CI workflows. Use when adding a new indicator, editing a `tools/performance/Perf.*.cs` file, after changing an indicator's hot path, when a perf script reports a regression, before refreshing `tools/performance/baselines/`, or when editing a `.github/workflows/test-performance*.yml` file.
---

# Performance testing

Run benchmarks through `tools/performance/perf.sh`, whose header lists the commands. `tools/performance/benchmarking.md` is the full guide.

```bash
bash tools/performance/perf.sh spot Ema   # the dev-loop check; matches by substring, so Dema and Tema run too
```

## Judging results

- Compare time only between commits run in one `perf-compare.sh` session (`spot` and `evaluate` use it), never against baselines or an earlier run: machine speed drifts too much.
- Read a ratio inside the worst control difference as noise, and discard a voided session (exit code 3). Confirm a suspected regression with more `--rounds` and a narrow `--filter`.
- A change to a benchmark itself moves its ratio, and a benchmark must have the same name at every compared ref.
- Put the session's `summary.md` table in the pull request.
- Allocations do not depend on the machine, so `perf.sh memory` compares them with the baselines. Run `perf.sh reset` only to record an intended allocation change, and commit the result with it.
- Optimization targets, not merge gates: BufferList ≤ 1.2x and StreamHub ≤ 1.5x the Series time, measured by the `StyleComparison` suite.

## Adding benchmarks

Add one method per supported style beside its neighbors in `Perf.Series.cs`, `Perf.Buffer.cs`, `Perf.Stream.cs`, and `Perf.StreamPruned.cs`, using catalog default parameters.

- A `Perf.Stream.cs` benchmark ends with `DetachedResults()`; a hub left subscribed slows every later operation.
- A renamed or new method has no baseline and goes unchecked until the next `reset`.
- Changing a baselined suite's job attributes invalidates its baselines. `Configurations/DefaultConfig.cs` already supplies exporters and the memory diagnoser.
- A new indicator also needs a `case` per style in `Perf.ManualTestDirect.cs` and its keyword in the `indicator` options of `test-performance-manual.yml`.
- `BASELINE_CLASSES` in `perf.sh` mirrors the no-argument list in `Program.cs`; change both together.

The `test-performance*.yml` workflows run on manual dispatch only. A new diagnostic suite needs a `suite` option and `case` arm in `test-performance.yml`.

## Hot paths

- No LINQ, boxing, or per-period allocation beyond the result.
- Carry the prior value and warmup state in locals or fields; do not read them back from the results (`results[i - 1]`, `this[^1]`).
- Scan a rolling window as a `RollingWindow<T>` span, not by enumerating a `Queue<T>`.
- Keep an opt-in check out of a method every period calls (`BufferList.AddInternal`): test the flag there and call a separate method.
- Convert each `decimal` price to `double` once (`ToBarDList` or field arrays), not inside a lookback loop.
- Do not vectorize an order-dependent sum with `Vector<T>`: the rounding change breaks exact parity.
