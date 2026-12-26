#!/usr/bin/env bash
#
# Performance regression detection for Stock Indicators benchmarks.
#
# Compares current BenchmarkDotNet results against committed baselines and
# reports regressions and improvements per benchmark method, in mean time and
# in bytes allocated per operation. Allocations do not depend on CPU speed, so
# --metric memory compares results from any machine against the baselines.
#
# Directory mode (default): pairs every "*-report-full.json" in the results
# directory with the same-named file in the baselines directory and compares
# them suite-by-suite. Only suites present in --current-dir are compared, so a
# filtered/spot run naturally compares just what it ran.
#
# Explicit-pair mode: compares a single --baseline-file against a --current-file.
#
# Paths default relative to this script (tools/performance), so it works from any
# working directory.
#
# Exit codes: 0 no regressions, 1 regressions found, 2 usage/IO error.
#
# Requires: jq
#
# Examples:
#   ./detect-regressions.sh
#   ./detect-regressions.sh --threshold 15 --memory-threshold 2
#   ./detect-regressions.sh --metric memory
#   ./detect-regressions.sh \
#     --baseline-file baselines/Performance.StreamIndicators-report-full.json \
#     --current-file  BenchmarkDotNet.Artifacts/results/Performance.StreamIndicators-report-full.json

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

BASELINE_FILE=""
CURRENT_FILE=""
BASELINE_DIR="$SCRIPT_DIR/baselines"
CURRENT_DIR="$SCRIPT_DIR/BenchmarkDotNet.Artifacts/results"
THRESHOLD=10
MEMORY_THRESHOLD=5
METRIC=all

usage() {
  sed -n '2,30p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --baseline-file) BASELINE_FILE="$2"; shift 2 ;;
    --current-file)  CURRENT_FILE="$2";  shift 2 ;;
    --baseline-dir)  BASELINE_DIR="$2";  shift 2 ;;
    --current-dir)   CURRENT_DIR="$2";   shift 2 ;;
    --threshold)     THRESHOLD="$2";     shift 2 ;;
    --memory-threshold) MEMORY_THRESHOLD="$2"; shift 2 ;;
    --metric)        METRIC="$2";        shift 2 ;;
    -h|--help)       usage; exit 0 ;;
    *) echo "Unknown argument: $1" >&2; usage; exit 2 ;;
  esac
done

case "$METRIC" in
  all|time|memory) ;;
  *) echo "Error: --metric must be all, time, or memory (got '$METRIC')." >&2; exit 2 ;;
esac

if ! command -v jq >/dev/null 2>&1; then
  echo "Error: jq is required but not found on PATH." >&2
  echo "Install it (e.g. 'winget install jqlang.jq', 'apt-get install jq', or 'brew install jq')." >&2
  exit 2
fi

echo "Performance Regression Detection"
echo "================================="
[[ "$METRIC" != memory ]] && echo "Time threshold: ${THRESHOLD}%"
[[ "$METRIC" != time ]] && echo "Allocation threshold: ${MEMORY_THRESHOLD}%"
echo

# Emit one compact JSON object per significant change: {metric, name, base, cur, pct}.
# Allocation changes under 8 bytes are rounding from averaging over operations, since no
# object is that small. An allocation in a method whose baseline allocates nothing has no
# percentage (pct null) and always counts as a regression.
compare_pair() {
  local base="$1" cur="$2"
  jq -c -n \
    --slurpfile b "$base" \
    --slurpfile c "$cur" \
    --arg metric "$METRIC" \
    --argjson t "$THRESHOLD" \
    --argjson mt "$MEMORY_THRESHOLD" '
      def key: .Type + "." + .Method;
      ($b[0].Benchmarks | map({key: key, value: .}) | from_entries) as $m
      | $c[0].Benchmarks[]
      | key as $k
      | select($m[$k] != null)
      | ( (select($metric != "memory")
           | {metric: "time", base: $m[$k].Statistics.Mean, cur: .Statistics.Mean, t: $t}
           | select(.base != null and .base > 0 and .cur != null)),
          (select($metric != "time")
           | {metric: "memory", base: $m[$k].Memory.BytesAllocatedPerOperation,
              cur: .Memory.BytesAllocatedPerOperation, t: $mt}
           | select(.base != null and .cur != null and ((.cur - .base) | fabs) >= 8)) )
      | . + {name: $k, pct: (if .base > 0 then ((.cur - .base) / .base) * 100 else null end)}
      | select(.pct == null or (.pct | fabs) > .t)
      | del(.t)
    '
}

# Collect (baseline, current) pairs
pairs=()  # each entry: "baseline<TAB>current"
if [[ -n "$BASELINE_FILE" || -n "$CURRENT_FILE" ]]; then
  if [[ -z "$BASELINE_FILE" || -z "$CURRENT_FILE" ]]; then
    echo "Error: --baseline-file and --current-file must be used together." >&2
    exit 2
  fi
  [[ -f "$BASELINE_FILE" ]] || { echo "Error: baseline not found: $BASELINE_FILE" >&2; exit 2; }
  [[ -f "$CURRENT_FILE"  ]] || { echo "Error: current not found: $CURRENT_FILE" >&2; exit 2; }
  pairs+=("$BASELINE_FILE"$'\t'"$CURRENT_FILE")
else
  [[ -d "$CURRENT_DIR" ]] || { echo "Error: results directory not found: $CURRENT_DIR" >&2; echo "Run benchmarks first (e.g. 'perf.sh evaluate')." >&2; exit 2; }
  shopt -s nullglob
  found=0
  for cf in "$CURRENT_DIR"/*-report-full.json; do
    found=1
    name="$(basename "$cf")"
    bf="$BASELINE_DIR/$name"
    if [[ -f "$bf" ]]; then
      pairs+=("$bf"$'\t'"$cf")
    else
      echo "Skipping (no baseline): $name"
    fi
  done
  shopt -u nullglob
  [[ "$found" -eq 1 ]] || { echo "Error: no '*-report-full.json' files in $CURRENT_DIR" >&2; exit 2; }
  [[ "${#pairs[@]}" -gt 0 ]] || { echo "Error: no result files matched a baseline in $BASELINE_DIR" >&2; exit 2; }
fi

# Compare all pairs, accumulate significant changes
changes=""
for pair in "${pairs[@]}"; do
  bf="${pair%%$'\t'*}"
  cf="${pair##*$'\t'}"
  suite="$(basename "$cf")"; suite="${suite#Performance.}"; suite="${suite%-report-full.json}"
  echo "Comparing ${suite} ..."
  out="$(compare_pair "$bf" "$cf")"
  [[ -n "$out" ]] && changes+="${out}"$'\n'
done
echo

# Round to 2 decimals inside jq so we never feed floats to printf.
r2() { echo "($1*100|round)/100"; }

# A change is a regression when the method got slower or allocates more.
SELECT_MODE="select(if \$mode == \"reg\" then (.pct == null or .pct > 0) else (.pct != null and .pct < 0) end)"

print_table() {
  # $1 = "reg" | "imp", $2 = "time" | "memory"
  local mode="$1" metric="$2" unit="ns"
  [[ "$metric" == memory ]] && unit="B/op"
  local rows
  rows="$(printf '%s' "$changes" | jq -rs --arg mode "$mode" --arg metric "$metric" '
      map(select(.metric == $metric) | '"$SELECT_MODE"')
      | sort_by(if .pct == null then -1e308 elif $mode == "reg" then -.pct else .pct end)
      | .[]
      | [ .name,
          (('"$(r2 .base)"')|tostring),
          (('"$(r2 .cur)"')|tostring),
          (if .pct == null then "new" else (('"$(r2 .pct)"')|tostring) end) ]
      | @tsv')"
  [[ -n "$rows" ]] || return 0
  if [[ "$metric" == memory ]]; then echo "Allocated per operation:"; else echo "Mean time:"; fi
  {
    printf 'Benchmark\tBaseline (%s)\tCurrent (%s)\tChange (%%)\n' "$unit" "$unit"
    printf '%s\n' "$rows"
  } | column -t -s $'\t'
  echo
}

count_changes() {
  # $1 = "reg" | "imp"
  [[ -z "$changes" ]] && { echo 0; return; }
  printf '%s' "$changes" | jq -rs --arg mode "$1" '[.[] | '"$SELECT_MODE"'] | length'
}

reg_count=$(count_changes reg)
imp_count=$(count_changes imp)

if [[ "$reg_count" -gt 0 ]]; then
  echo "[!] Performance regressions detected ($reg_count)"
  echo "============================================"
  print_table reg time
  print_table reg memory
else
  echo "[OK] No performance regressions detected."
  echo
fi

if [[ "$imp_count" -gt 0 ]]; then
  echo "[+] Performance improvements detected ($imp_count)"
  echo "============================================"
  print_table imp time
  print_table imp memory
fi

if [[ "$reg_count" -gt 0 ]]; then
  echo "Performance regression check failed. Please review the results above."
  exit 1
fi

echo "Performance regression check passed."
exit 0
