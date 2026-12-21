#!/usr/bin/env bash
#
# Paired performance comparison between commits.
#
#   ./perf-compare.sh [options] <reference> <ref> [<ref> ...]
#
# Builds each ref in its own temporary worktree (a ref of "." is this checkout
# as it stands, uncommitted changes included), then runs the same benchmarks
# for every ref in alternating rounds within one session. Each ref is compared
# with the reference from the same round, so machine drift between rounds
# cancels. Stored result files play no part.
#
# A discarded warm-up pass runs first. Every round also runs the reference a
# second time as a control. When the control differs from the reference by
# more than --tolerance, the session was too noisy and its ratios are not to be
# trusted (exit 3).
#
# On Windows the script pins itself to --affinity and turns processor boost
# off for the session, then restores the boost setting.
#
# Options:
#   --rounds N        Rounds to run (default 2). Odd rounds run the refs in the
#                     order given, even rounds in reverse.
#   --filter GLOB     BenchmarkDotNet filter; repeat for more. Replaces the
#                     default cohort.
#   --affinity MASK   Processor affinity mask (default 4095, the P-cores of an
#                     i9-13900H).
#   --tolerance PCT   Largest control difference that keeps a session valid
#                     (default 5).
#   --out DIR         Where to write results.tsv and summary.md (default
#                     BenchmarkDotNet.Artifacts/compare/<timestamp>).
#
# Exit codes: 0 valid session, 2 usage or build error or nothing to compare,
# 3 control out of tolerance.
#
# Requires: jq
#
# Examples:
#   ./perf-compare.sh 3.1.1 HEAD
#   ./perf-compare.sh --filter '*Indicators.*Ema*' origin/main .
#   ./perf-compare.sh --rounds 3 --filter '*Indicators.ToStochBatch' 3.1.0 3.1.1 HEAD

set -euo pipefail

SCRIPT_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/$(basename "${BASH_SOURCE[0]}")"
SCRIPT_DIR="$(dirname "$SCRIPT_PATH")"

# a pinned re-run receives its arguments through the environment
if [[ -n "${PERF_COMPARE_PINNED:-}" ]]; then
  mapfile -t REPLAY <<<"${PERF_COMPARE_ARGS:-}"
  set -- "${REPLAY[@]}"
fi

ROUNDS=2
AFFINITY=4095
TOLERANCE=5
OUT=""
FILTERS=()
REFS=()

# Default cohort: benchmarks present since v3.0.0 that cover the shared paths
# (rolling windows, Wilder smoothing, EMA chains, the bar provider).
COHORT=(
  '*SeriesIndicators.ToSmaBatch' '*SeriesIndicators.ToEmaBatch' '*SeriesIndicators.ToRsiBatch'
  '*SeriesIndicators.ToStochBatch' '*SeriesIndicators.ToBollingerBandsBatch' '*SeriesIndicators.ToAdxBatch'
  '*BufferIndicators.SmaList' '*BufferIndicators.EmaList' '*BufferIndicators.RsiList'
  '*BufferIndicators.StochList' '*BufferIndicators.AdxList'
  '*StreamIndicators.BarHub' '*StreamIndicators.SmaHub' '*StreamIndicators.EmaHub'
  '*StreamIndicators.RsiHub' '*StreamIndicators.StochHub'
)

usage() {
  sed -n '2,41p' "$SCRIPT_PATH" | sed 's/^# \{0,1\}//'
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --rounds)    ROUNDS="$2";    shift 2 ;;
    --filter)    FILTERS+=("$2"); shift 2 ;;
    --affinity)  AFFINITY="$2";  shift 2 ;;
    --tolerance) TOLERANCE="$2"; shift 2 ;;
    --out)       OUT="$2";       shift 2 ;;
    -h|--help)   usage; exit 0 ;;
    -*)          echo "Unknown option: $1" >&2; usage; exit 2 ;;
    *)           REFS+=("$1"); shift ;;
  esac
done

if [[ ${#REFS[@]} -lt 2 ]]; then
  echo "Give a reference and at least one ref to compare." >&2
  usage
  exit 2
fi

command -v jq >/dev/null || { echo "jq is required." >&2; exit 2; }
[[ ${#FILTERS[@]} -gt 0 ]] || FILTERS=("${COHORT[@]}")

IS_WINDOWS=false
[[ "${OSTYPE:-}" == msys* || "${OSTYPE:-}" == cygwin* ]] && IS_WINDOWS=true

# Pin: bash cannot set its own affinity, so start again under a pinned parent.
if $IS_WINDOWS && [[ -z "${PERF_COMPARE_PINNED:-}" ]]; then
  ARGS=(--rounds "$ROUNDS" --affinity "$AFFINITY" --tolerance "$TOLERANCE")
  [[ -n "$OUT" ]] && ARGS+=(--out "$OUT")
  for f in "${FILTERS[@]}"; do ARGS+=(--filter "$f"); done
  ARGS+=("${REFS[@]}")
  PERF_COMPARE_ARGS="$(printf '%s\n' "${ARGS[@]}")"
  export PERF_COMPARE_ARGS PERF_COMPARE_PINNED=1
  exec powershell.exe -NoProfile -Command \
    "[Diagnostics.Process]::GetCurrentProcess().ProcessorAffinity=[IntPtr]$AFFINITY; & '$(cygpath -w "$BASH")' '$(cygpath -w "$SCRIPT_PATH")'; exit \$LASTEXITCODE"
fi

REPO_ROOT="$(git -C "$SCRIPT_DIR" rev-parse --show-toplevel)"
STAMP="$(date +%Y%m%d-%H%M%S)"
OUT="${OUT:-$SCRIPT_DIR/BenchmarkDotNet.Artifacts/compare/$STAMP}"
WORK="${TMPDIR:-/tmp}/perf-compare-$STAMP"
mkdir -p "$OUT" "$WORK"
TSV="$OUT/results.tsv"
: >"$TSV"

BOOST_GUID=be337238-0d82-4146-a960-4f3749d470c7
BOOST_BEFORE=""

restore() {
  if [[ -n "$BOOST_BEFORE" ]]; then
    powercfg //setacvalueindex SCHEME_CURRENT SUB_PROCESSOR "$BOOST_GUID" "$BOOST_BEFORE" >/dev/null || true
    powercfg //setactive SCHEME_CURRENT >/dev/null || true
  fi
  for d in "$WORK"/*/; do
    if [[ -d "$d" ]]; then git -C "$REPO_ROOT" worktree remove --force "$d" >/dev/null 2>&1 || true; fi
  done
  rm -rf "$WORK"
}
trap restore EXIT

BOOST_NOTE="unchanged (not Windows)"
if $IS_WINDOWS; then
  hex="$(powercfg //qh SCHEME_CURRENT SUB_PROCESSOR "$BOOST_GUID" | grep 'Current AC' | grep -oE '0x[0-9a-fA-F]+' || true)"
  if [[ -n "$hex" ]]; then
    BOOST_BEFORE=$((hex))
    powercfg //setacvalueindex SCHEME_CURRENT SUB_PROCESSOR "$BOOST_GUID" 0 >/dev/null
    powercfg //setactive SCHEME_CURRENT >/dev/null
    BOOST_NOTE="off for the session (was $BOOST_BEFORE)"
  else
    BOOST_NOTE="unchanged (setting not readable)"
  fi
fi

# Resolve and build every ref once.
LABELS=()
DIRS=()
for ref in "${REFS[@]}"; do
  if [[ "$ref" == "." ]]; then
    sha="worktree"
    dir="$REPO_ROOT"
  else
    sha="$(git -C "$REPO_ROOT" rev-parse --short=8 "$ref^{commit}")" || { echo "Unknown ref: $ref" >&2; exit 2; }
    dir="$WORK/$sha"
  fi
  if [[ ! -f "$OUT/build-$sha.log" ]]; then
    [[ "$ref" == "." ]] || git -C "$REPO_ROOT" worktree add --detach "$dir" "$sha" >/dev/null 2>&1
    echo "Building $ref ($sha) ..."
    if ! ( cd "$dir/tools/performance" && dotnet build -c Release --nologo -v quiet ) >"$OUT/build-$sha.log" 2>&1; then
      echo "Build failed for $ref; see $OUT/build-$sha.log" >&2
      exit 2
    fi
  fi
  LABELS+=("$ref@$sha")
  DIRS+=("$dir")
done

# One pass: run the benchmarks for one ref and append its medians.
run_pass() {
  local round="$1" label="$2" dir="$3"
  local perf="$dir/tools/performance"
  echo "  round $round  $label  $(date +%T)"
  rm -rf "$perf/BenchmarkDotNet.Artifacts/results"
  ( cd "$perf" && dotnet run -c Release --no-build -- --filter "${FILTERS[@]}" --launchCount 1 ) \
    >"$OUT/run-$round-${label//[^A-Za-z0-9._@-]/_}.log" 2>&1 || true
  local found=false
  for json in "$perf"/BenchmarkDotNet.Artifacts/results/*-report-full.json; do
    [[ -f "$json" ]] || continue
    found=true
    jq -r --arg r "$round" --arg l "$label" '
      .Benchmarks[] | select(.Statistics != null)
      | [$r, $l, ((.Type | sub("Indicators$"; "")) + "." + .Method),
         .Statistics.Median, (.Memory.BytesAllocatedPerOperation // "")] | @tsv' "$json" >>"$TSV"
  done
  $found || echo "    no results for $label; see its run log in $OUT" >&2
}

CONTROL="control@${LABELS[0]#*@}"
count=${#LABELS[@]}

# The first pass after the builds runs slow, so one pass is run and discarded.
run_pass 0 "warmup@${LABELS[0]#*@}" "${DIRS[0]}"
for ((round = 1; round <= ROUNDS; round++)); do
  if ((round % 2 == 1)); then
    for ((i = 0; i < count; i++)); do run_pass "$round" "${LABELS[i]}" "${DIRS[i]}"; done
    run_pass "$round" "$CONTROL" "${DIRS[0]}"
  else
    run_pass "$round" "$CONTROL" "${DIRS[0]}"
    for ((i = count - 1; i >= 0; i--)); do run_pass "$round" "${LABELS[i]}" "${DIRS[i]}"; done
  fi
done

# Summarize: each ref against the reference of the same round, median across rounds.
SUMMARY="$OUT/summary.md"
ORDER="${LABELS[*]:1} $CONTROL"
awk -F'\t' -v ref="${LABELS[0]}" -v control="$CONTROL" -v order="$ORDER" -v tol="$TOLERANCE" \
    -v rounds="$ROUNDS" -v affinity="$AFFINITY" -v boost="$BOOST_NOTE" -v windows="$IS_WINDOWS" '
  function median(list, n,    i, j, t) {
    for (i = 1; i <= n; i++) for (j = i + 1; j <= n; j++) if (list[j] < list[i]) { t = list[i]; list[i] = list[j]; list[j] = t }
    return n % 2 ? list[(n + 1) / 2] : (list[n / 2] + list[n / 2 + 1]) / 2
  }
  { time[$1, $2, $3] = $4; bench[$3] = 1; if ($2 == ref) base[$3, $1] = $4 }
  END {
    n = split(order, labels, " ")
    printf "# Paired comparison against %s\n\n", ref
    printf "Rounds: %d. Affinity: %s. Processor boost: %s.\n\n", rounds, (windows == "true" ? affinity : "not pinned"), boost
    printf "Each cell is the time relative to the reference in the same round, median across rounds. "
    printf "Below 1.00 is faster.\n\n"
    printf "| Benchmark | Reference (us) |"; for (c = 1; c <= n; c++) printf " %s |", labels[c]; print ""
    printf "| --- | --- |"; for (c = 1; c <= n; c++) printf " --- |"; print ""
    m = 0; for (name in bench) names[++m] = name
    for (i = 2; i <= m; i++) { t = names[i]; for (j = i - 1; j >= 1 && names[j] > t; j--) names[j + 1] = names[j]; names[j + 1] = t }
    for (b = 1; b <= m; b++) {
      k = 0; for (r = 1; r <= rounds; r++) if ((names[b], r) in base) refs[++k] = base[names[b], r]
      if (k == 0) continue
      printf "| %s | %.2f |", names[b], median(refs, k) / 1000
      for (c = 1; c <= n; c++) {
        k = 0
        for (r = 1; r <= rounds; r++)
          if ((r, labels[c], names[b]) in time && (names[b], r) in base) ratios[++k] = time[r, labels[c], names[b]] / base[names[b], r]
        if (k == 0) { printf " - |"; continue }
        x = median(ratios, k); printf " %.2f |", x
        logsum[c] += log(x); cells[c]++
        if (labels[c] == control) { d = x > 1 ? x - 1 : 1 - x; if (d > worst) worst = d }
      }
      print ""
    }
    printf "| **Geometric mean** | |"
    for (c = 1; c <= n; c++) if (cells[c]) printf " **%.2f** |", exp(logsum[c] / cells[c]); else printf " - |"
    print ""
    if (!cells[n]) {
      printf "\n**No comparison:** no benchmark ran at both the reference and the control. "
      printf "A benchmark added after the reference does not exist there.\n"
      exit 2
    }
    gm = exp(logsum[n] / cells[n])
    drift = (gm > 1 ? gm - 1 : 1 - gm) * 100
    printf "\nControl: geometric mean differs from the reference by %.1f%%, the worst single benchmark by %.1f%%.\n", drift, worst * 100
    if (drift > tol) { printf "\n**Session void:** the control is outside the %s%% tolerance.\n", tol; exit 3 }
    printf "\nSession valid: the control is within the %s%% tolerance. Treat a ratio inside the worst control difference as noise.\n", tol
  }' "$TSV" >"$SUMMARY" && status=0 || status=$?

# Returning, rather than calling exit, from the last command keeps ShellCheck able to see the EXIT trap.
report() {
  cat "$SUMMARY"
  echo
  echo "Results: $OUT"
  return "$status"
}
report
