#!/usr/bin/env bash
set -euo pipefail

# Regenerates the downloadable examples ZIP from docs/examples.
# Includes only source files (tracked or untracked-but-not-ignored),
# so bin/, obj/, .vs/ and other ignored build artifacts are excluded.
# Docs-site-only files (Vue components, chart scripts) are also excluded.
# Output is reproducible: the same sources give a byte-identical ZIP, so a
# rerun leaves nothing to commit. Entries are sorted in the C locale and carry
# one fixed time, never a file's checkout time. bsdtar and Info-ZIP encode
# entries differently, so machines match when they use the same tool.

ROOT_DIR="$(cd "$(dirname "$0")/../.." && pwd)"
SRC_DIR="$ROOT_DIR/docs/examples"
OUT_FILE="$ROOT_DIR/docs/.vitepress/public/FacioQuo.Stock.Indicators-Examples.zip"

# docs-site files that are not part of the Examples solution
EXCLUDES=(
  "*.vue"
  "*.ts"
  "custom-chart.md"
)

# One fixed entry time, 2020-01-01T00:00:00Z, and a fixed sort order
STAMP_EPOCH=1577836800
STAMP_TOUCH="202001010000.00"
export TZ=UTC LC_ALL=C

echo "📦 Building $(basename "$OUT_FILE") from docs/examples..."

cd "$SRC_DIR"

FILES=()
while IFS= read -r f; do
  skip=false
  for pattern in "${EXCLUDES[@]}"; do
    # shellcheck disable=SC2053
    if [[ "$(basename "$f")" == $pattern ]]; then
      skip=true
      break
    fi
  done
  if [ "$skip" = false ] && [ -f "$f" ]; then
    FILES+=("$f")
  fi
done < <(git ls-files --cached --others --exclude-standard . | sort -u)

if [ ${#FILES[@]} -eq 0 ]; then
  echo "❌ No files found in $SRC_DIR" >&2
  exit 1
fi

TMP_FILE="$(mktemp -u).zip"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

# bsdtar (tar.exe on Windows and macOS) builds from an mtree manifest, which
# sets each entry's time and mode, so no file system timestamps reach the ZIP.
if command -v bsdtar >/dev/null 2>&1; then
  BSDTAR=(bsdtar)
elif [ -x /c/Windows/System32/tar.exe ]; then
  BSDTAR=(/c/Windows/System32/tar.exe)
else
  BSDTAR=()
fi

if [ ${#BSDTAR[@]} -gt 0 ]; then
  MANIFEST="$WORK/manifest.mtree"
  {
    echo "#mtree"
    for f in "${FILES[@]}"; do
      # mtree escapes a space in a path as \040
      name="${f// /'\040'}"
      echo "$name type=file mode=0644 uid=0 gid=0 time=$STAMP_EPOCH contents=$name"
    done
  } >"$MANIFEST"
  out="$TMP_FILE"
  manifest="$MANIFEST"
  if command -v cygpath >/dev/null 2>&1; then
    # Windows tar.exe needs Windows-style paths
    out="$(cygpath -w "$TMP_FILE")"
    manifest="$(cygpath -w "$MANIFEST")"
  fi
  "${BSDTAR[@]}" --format zip -cf "$out" "@$manifest"
elif command -v zip >/dev/null 2>&1; then
  # Info-ZIP takes times and modes from the files, so zip copies stamped with the fixed time and mode;
  # -X leaves out the extra time and owner fields.
  for f in "${FILES[@]}"; do
    mkdir -p "$WORK/files/$(dirname "$f")"
    cp "$f" "$WORK/files/$f"
    chmod 0644 "$WORK/files/$f"
    touch -t "$STAMP_TOUCH" "$WORK/files/$f"
  done
  (cd "$WORK/files" && printf '%s\n' "${FILES[@]}" | zip -q -X "$TMP_FILE" -@)
else
  echo "❌ Requires 'bsdtar' (tar.exe on Windows) or 'zip' to create the archive" >&2
  exit 1
fi

mv -f "$TMP_FILE" "$OUT_FILE"

printf '  %s\n' "${FILES[@]}"
echo ""
echo "✅ Wrote ${#FILES[@]} files to ${OUT_FILE#"$ROOT_DIR"/}"
