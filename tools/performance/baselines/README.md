# Performance baselines

Committed BenchmarkDotNet results whose bytes allocated per operation `perf.sh memory` compares new runs against. Their times are a record of one run on one machine and are not compared; time is compared between commits in one session. To run benchmarks or refresh these files, see the [benchmarking guide](../benchmarking.md); it also lists which suites form the [baseline set](../benchmarking.md#the-baseline-set).

## Files

Each suite in the baseline set has two files, which `perf.sh reset` copies from `BenchmarkDotNet.Artifacts/results/`:

- `Performance.<Suite>-report-full.json` — machine-readable; the input to the allocation check
- `Performance.<Suite>-report-github.md` — human-readable tables for review

Both are committed. This folder's `.gitignore` excludes only `*.zip` exports.

`perf.sh reset` lists any `Performance.*` file here whose suite is no longer in the baseline set; `perf.sh reset --prune` deletes them.

Refresh baselines only when allocations changed on purpose, in the same change. Use git history for older baselines.
