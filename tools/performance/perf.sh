#!/usr/bin/env bash
#
# One entry point for indicator performance benchmarking.
#
#   ./perf.sh spot <indicator> [style] [--base <ref>]
#                                 Time one indicator (style = Series|Buffer|Stream|All,
#                                 default All) in this checkout against a base commit, in
#                                 one paired session. The base defaults to where this
#                                 branch left origin/main.
#   ./perf.sh evaluate [<ref>]    Time the default cohort in this checkout against a
#                                 reference commit, in one paired session. The reference
#                                 defaults to the latest release tag.
#   ./perf.sh memory              Run the full baseline suite and compare bytes allocated
#                                 per operation with the committed baselines.
#   ./perf.sh reset               Run the full baseline suite and replace the committed
#                                 baseline files in baselines/.
#   ./perf.sh reset --prune       ...also delete baseline files no longer in the set.
#
# Time is always compared between two builds run in the same session, by
# perf-compare.sh, never against a stored result: a stored time records the
# machine as much as the code. Allocations do not depend on the machine, so
# they are compared with the committed baselines.
#
# The BASELINE SET matches the no-argument `dotnet run -c Release` default in
# Program.cs: SeriesIndicators, BufferIndicators, StreamIndicators,
# StreamPrunedIndicators, StreamObserver, Utility, UtilityNullMath, UtilityStdDev. StyleComparison,
# StreamExternal, and ManualTestDirect are diagnostics and are NOT baselined.
#
# memory/reset run the full suite (over an hour). All but reset require jq.
#
# Examples:
#   ./perf.sh spot Ema
#   ./perf.sh spot Adx Stream
#   ./perf.sh spot Stoch --base 3.1.1
#   ./perf.sh evaluate
#   ./perf.sh memory

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
RESULTS_DIR="$SCRIPT_DIR/BenchmarkDotNet.Artifacts/results"
BASELINE_DIR="$SCRIPT_DIR/baselines"

# Baseline set. Keep in sync with the no-arg run list in Program.cs.
BASELINE_CLASSES=(
  Performance.SeriesIndicators
  Performance.BufferIndicators
  Performance.StreamIndicators
  Performance.StreamPrunedIndicators
  Performance.StreamObserver
  Performance.Utility
  Performance.UtilityNullMath
  Performance.UtilityStdDev
)

usage() {
  cat <<'EOF'
Usage:
  ./perf.sh spot <indicator> [Series|Buffer|Stream|All] [--base <ref>]
  ./perf.sh evaluate [<ref>]
  ./perf.sh memory
  ./perf.sh reset [--prune]

Baseline set: SeriesIndicators, BufferIndicators, StreamIndicators, StreamPrunedIndicators, StreamObserver, Utility, UtilityNullMath, UtilityStdDev
EOF
}

clear_results() {
  if [[ -d "$RESULTS_DIR" ]]; then
    rm -f "$RESULTS_DIR"/*-report-*.json "$RESULTS_DIR"/*-report-*.md 2>/dev/null || true
  fi
}

run_full() {
  echo "Running full baseline suite: dotnet run -c Release"
  ( cd "$SCRIPT_DIR" && dotnet run -c Release )
}

cmd_reset() {
  local prune=0
  [[ "${1:-}" == "--prune" ]] && prune=1

  clear_results
  run_full

  echo
  echo "Copying baseline files ..."
  local copied=0
  for class in "${BASELINE_CLASSES[@]}"; do
    for ext in report-full.json report-github.md; do
      src="$RESULTS_DIR/$class-$ext"
      if [[ -f "$src" ]]; then
        cp -f "$src" "$BASELINE_DIR/$class-$ext"
        copied=$((copied + 1))
      else
        echo "  WARNING: expected result missing: $class-$ext"
      fi
    done
  done
  echo "Copied $copied baseline file(s) to $BASELINE_DIR"

  # Detect committed baseline files no longer in the set
  local known=()
  for class in "${BASELINE_CLASSES[@]}"; do
    known+=("$class-report-full.json" "$class-report-github.md")
  done
  shopt -s nullglob
  local stale=()
  for f in "$BASELINE_DIR"/Performance.*-report-*; do
    local name; name="$(basename "$f")"
    local is_known=0
    for k in "${known[@]}"; do [[ "$k" == "$name" ]] && is_known=1 && break; done
    [[ "$is_known" -eq 0 ]] && stale+=("$f")
  done
  shopt -u nullglob

  if [[ "${#stale[@]}" -gt 0 ]]; then
    echo
    if [[ "$prune" -eq 1 ]]; then
      for f in "${stale[@]}"; do rm -f "$f"; echo "  Pruned: $(basename "$f")"; done
    else
      echo "Stale baseline files NOT in the baseline set (re-run with --prune to remove):"
      for f in "${stale[@]}"; do echo "  $(basename "$f")"; done
    fi
  fi

  echo
  echo "Baseline reset complete. Review 'git diff' before committing."
}

cmd_evaluate() {
  local ref="${1:-}"
  if [[ -z "$ref" ]]; then
    ref="$(git -C "$SCRIPT_DIR" describe --tags --abbrev=0 --match '[0-9]*' --exclude '*-*')"
  fi
  exec bash "$SCRIPT_DIR/perf-compare.sh" "$ref" .
}

cmd_memory() {
  clear_results
  run_full
  echo
  exec bash "$SCRIPT_DIR/detect-regressions.sh" --metric memory
}

cmd_spot() {
  local indicator="" style="All" base=""
  while [[ $# -gt 0 ]]; do
    case "$1" in
      --base) base="$2"; shift 2 ;;
      *) if [[ -z "$indicator" ]]; then indicator="$1"; else style="$1"; fi; shift ;;
    esac
  done
  if [[ -z "$indicator" ]]; then
    echo "Error: spot requires an indicator name (e.g. './perf.sh spot Ema')." >&2
    usage
    exit 2
  fi

  local classes=()
  case "$style" in
    Series) classes=(Performance.SeriesIndicators) ;;
    Buffer) classes=(Performance.BufferIndicators) ;;
    Stream) classes=(Performance.StreamIndicators Performance.StreamPrunedIndicators) ;;
    All)    classes=(Performance.SeriesIndicators Performance.BufferIndicators Performance.StreamIndicators Performance.StreamPrunedIndicators) ;;
    *) echo "Error: invalid style '$style' (Series|Buffer|Stream|All)." >&2; exit 2 ;;
  esac

  local filters=()
  for c in "${classes[@]}"; do filters+=(--filter "$c.*$indicator*"); done

  [[ -n "$base" ]] || base="$(git -C "$SCRIPT_DIR" rev-parse --short=8 "$(git -C "$SCRIPT_DIR" merge-base origin/main HEAD)")"
  exec bash "$SCRIPT_DIR/perf-compare.sh" "${filters[@]}" "$base" .
}

case "${1:-}" in
  reset)    shift; cmd_reset "$@" ;;
  evaluate) shift; cmd_evaluate "$@" ;;
  memory)   shift; cmd_memory "$@" ;;
  spot)     shift; cmd_spot "$@" ;;
  -h|--help|"") usage; exit 2 ;;
  *) echo "Unknown command: $1" >&2; usage; exit 2 ;;
esac
