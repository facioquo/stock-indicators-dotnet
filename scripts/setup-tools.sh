#!/usr/bin/env bash
#
# Install the developer tools this repository needs beyond pnpm and its packages:
#
#   .NET local tools — from dotnet-tools.json
#   ShellCheck       — `pnpm run lint:sh`, and actionlint's run: pass
#   actionlint       — `pnpm run lint:workflows`
#   Chromium         — the website's Playwright suites
#
# Run it with the `Setup: Developer tools` VS Code task, which installs the Node
# packages first. Node, pnpm, gh, and Go are the machine's setup, not this script's.
#
# Idempotent: a tool already present is left alone. Uses winget on Windows (Git
# Bash), Homebrew on macOS, and apt on Debian/Ubuntu (WSL included). A failed
# step is reported, the rest continue, and the exit status is then non-zero.

set -uo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.." || exit 1

missing=0
report_install() { printf "   ✅ %s installed.\n" "$1"; }
report_present() { printf "   ℹ️  %s already installed.\n" "$1"; }
report_failed() { printf "   ❌ %s install failed.\n" "$1"; missing=$((missing + 1)); }

is_windows=false
case "${OS:-} $(uname -s 2>/dev/null || true)" in
  *Windows_NT* | *MINGW* | *MSYS* | *CYGWIN*) is_windows=true ;;
esac

# Run apt-get with sudo only when needed (root containers often lack sudo)
apt_run() {
  if [[ "$(id -u)" -eq 0 ]]; then apt-get "$@"; else sudo apt-get "$@"; fi
}

# try_install <brew formula> <apt package> <winget id>
# An empty name means that manager has no suitable package.
apt_updated=false
try_install() {
  if ${is_windows}; then
    [[ -n "$3" ]] && winget install --id "$3" --exact --silent \
      --accept-package-agreements --accept-source-agreements > /dev/null
  elif command -v brew > /dev/null 2>&1; then
    [[ -n "$1" ]] && brew install "$1" > /dev/null
  elif command -v apt-get > /dev/null 2>&1; then
    ${apt_updated} || apt_run update -qq > /dev/null
    apt_updated=true
    [[ -n "$2" ]] && apt_run install -y -qq "$2" > /dev/null
  else
    return 1
  fi
}

# install <command> <brew formula> <apt package> <winget id>
install() {
  if command -v "$1" > /dev/null 2>&1; then
    report_present "$1"
  elif try_install "$2" "$3" "$4"; then
    report_install "$1"
    ! ${is_windows} || printf "      Restart the terminal to pick up PATH.\n"
  else
    report_failed "$1"
  fi
}

# install_actionlint <40-character commit>
# Built with Go: released v1.7.12 hangs on a run: script over 64 KiB, and no
# package manager has the fix yet.
install_actionlint() {
  local ref="$1" go
  if [[ -z "${ref}" ]]; then
    report_failed "actionlint (no pinned commit found)"
    return
  fi
  if grep -q "${ref:0:12}" < <(actionlint -version 2> /dev/null); then
    report_present "actionlint"
    return
  fi
  go=$(command -v go || true)
  [[ -n "${go}" || ! -x /usr/local/go/bin/go ]] || go=/usr/local/go/bin/go
  if [[ -n "${go}" ]] && "${go}" install "github.com/rhysd/actionlint/cmd/actionlint@${ref}"; then
    report_install "actionlint at ${ref:0:12}"
    if ! command -v actionlint > /dev/null 2>&1; then
      printf "   ⚠️  actionlint is in Go's bin directory, which is not on PATH; add it.\n"
    elif ! grep -q "${ref:0:12}" < <(actionlint -version 2> /dev/null); then
      printf "   ⚠️  %s comes first on PATH and is a release build; remove it.\n" "$(command -v actionlint)"
    fi
  else
    report_failed "actionlint (needs Go to build ${ref:0:12})"
  fi
}

printf """
╔════════════════════════════════════╗
║  SETTING UP DEVELOPER TOOLS ...    ║
╚════════════════════════════════════╝
"""

if dotnet tool restore > /dev/null; then
  report_install ".NET local tools"
else
  report_failed ".NET local tools"
fi

install shellcheck shellcheck shellcheck koalaman.shellcheck

# The commit environment-setup pins in facioquo/agentics.
install_actionlint 011a6d15e749bb3f2d771eed9c7aa0e7e3e10ee7

# The pinned Playwright's headless shell; it skips a browser already present.
if pnpm --filter ./docs exec playwright install --only-shell chromium > /dev/null; then
  report_install "Playwright Chromium (headless shell)"
else
  report_failed "Playwright Chromium"
fi

if ((missing > 0)); then
  printf "\n%d step(s) failed; see the ❌ lines above.\n\n" "${missing}"
  exit 1
fi
printf """
╭────────────────────────────────────╮
   🚀 tool setup complete!
╰────────────────────────────────────╯

"""
