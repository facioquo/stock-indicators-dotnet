---
name: code-completion
description: Quality gates for finishing work in this repository — dead-code cleanup, fixers, build, unit tests, documentation, change notes, and Obsolete migration shims. Use before reporting any implementation, bug fix, or refactor as done, before committing, and when a CI quick-check, lint, or build step fails.
---

# Code completion

Run these gates in order before reporting work as done. `.vscode/tasks.json` has a task for each; `Verify: All` runs the read-only set. They are not all of CI: some checks run only in CI, on demand, or after merge.

1. Remove dead code, debugging output, and scratch files.
2. `pnpm run lint:fix`. An unfixable ESLint or markdownlint finding stops the later fixers, so fix it and rerun. A .NET finding with no code fix surfaces in the build.
3. `dotnet build "Stock.Indicators.slnx" -v minimal --nologo -warnAsError`. CI builds with `-warnAsError`, so a warning that passes a plain local build fails there.
4. Run the unit tests (commands in `tests/README.md`), and the regression tests when an indicator's calculation changed.
5. For a public API or behavior change, update the XML docs, the indicator page (documentation skill), and any [migration shim](#migration-shims). When users of the packages would notice the change, including a speedup or a guidance server change, add or update its note in `.changes/`. Read `.changes/AGENTS.md` first: it says who the note is for, what never gets one, and the pattern and length limit for each kind.
6. `pnpm run lint`.
7. When anything under `docs/` changed, run the [docs site tests](#docs-site-tests).

Fix the cause of a warning; never suppress or defer it to get a gate green. Do not use `dotnet test "Stock.Indicators.slnx"` as the unit gate: it also runs the slow regression and integration categories, which spawn the SSE test server.

A new or changed indicator has a larger file set, which the indicator-series skill's checklist owns.

## Docs site tests

Pull request CI runs only some of the Playwright projects, by design. Run from `docs/` in Git Bash:

```bash
PARITY_ONLY=1 pnpm exec playwright test --project=parity
pnpm exec playwright test --project=layout --project=agent-features --project=a11y --project=analytics --project=offline
```

Run `pnpm run test:links` when links or anchors changed; a 429 or 503 from an external host is transient.

## Migration shims

A public v3 member is renamed or removed only behind an `[Obsolete]`, `[ExcludeFromCodeCoverage]` shim in `src/Obsolete/`, with a message naming the replacement.

A rename adds a delegating member to `Obsolete.V4.cs` with `[Obsolete("Use … instead.", false)]`, so existing callers compile with a warning.
