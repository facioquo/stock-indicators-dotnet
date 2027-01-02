# REVIEW.md

## Direction

- **Purpose:** mathematically exact, fast technical indicators that .NET developers can depend on in production.
- **Now:** streaming hubs that match batch results and save, restore, and recover their state; one consistent naming across every indicator's public types; and developer guidance released with each library version.
- **Not here:** fetching market data, charting, or hosting a service; the library computes from the bars its caller supplies.
- **Source:** [open Epics](https://github.com/facioquo/stock-indicators-dotnet/issues?q=is%3Aissue%20state%3Aopen%20type%3AEpic)

## Always check

- Are the diff and pull request materials free of private personal information and, in this public repository, of sensitive organizational information, including confidential or proprietary material?
- Does the change leave every existing public API caller compiling and behaving the same, or does the pull request description name each break and the version it targets?
- Does a change to an indicator's calculation keep its Series, BufferList, and StreamHub results identical, with tests that show it?
- Does a changed file under `tests/Library/TestData/results` come with a reason in the pull request description for every value that moved, and leave every indicator the change does not name unchanged?
- Does a change to an indicator's parameters, defaults, results, or warmup also update its catalog listing and its documentation page, including warmup guidance, parameter constraints, and an example?
- Does a change that users of the packages would notice add or update an accurate note in `.changes/`? Does every note meet [.changes/AGENTS.md](.changes/AGENTS.md): in the pattern for its kind, written for someone who uses the packages, with no internals, and nothing they wouldn't notice or need to know? Recommend deleting a note that fails the second test.
- Does a change to an indicator's calculation or hot path, or to shared streaming, buffer, or math code, report a performance spot check (`bash tools/performance/perf.sh spot <Indicator>`) for each indicator it touches, or `perf.sh evaluate` for shared code? The spot check times the change against its base commit in one session. When the pull request reports none, recommend the check and name the indicators to run; a time ratio over 1.10 from a valid session, beyond that session's worst control difference, is a finding.

## Must, should, never

- **Must:** a finding that rests on a [project principle](docs/PRINCIPLES.md) names it.
- **Must:** an analyzer or compiler warning suppression carries its justification beside it.
- **Never:** the null-forgiving operator (`!`) where a null check, a pattern, `?? throw`, or a nullable annotation works; it hides a missing null check. Report each avoidable use a change adds, in tests too, and suggest the replacement. A use with no simple alternative is acceptable, such as a test that passes `null!` to check that the call rejects null.
- **Never:** ask for a full-suite run (`perf.sh memory` or `reset`), which takes over an hour, where spot checks cover the change; or for any performance check on a change to docs, tests, or tooling alone.

## Severity

- A numerically wrong result, or a public API break the pull request does not name, blocks the merge.
- When findings trade off, weigh correctness first, then backward compatibility, then performance, then new features.

## Do not report

- Formatting, analyzer, and Markdown lint findings; CI enforces them.
- An `OverflowException` from `decimal` arithmetic on prices no financial market produces, such as a composite bar price near 10²⁸; the library lets it throw by design.
- A `tsx` devDependency or `tsx <file>.ts` script: repository scripts run under `tsx` by design, even where Node can strip types. Never suggest `node <file>.ts`.
- That a change to `.github/zizmor.yml` or `.github/actionlint.yaml` does not trigger the workflow lint: only workflow file changes trigger it, by design.
- That linter installs are unpinned, by design: actionlint is built from `main`, not a pinned commit or `@latest`, and rebuilt on every setup.
- That a `global.json` pins no .NET SDK version, by design: builds use the latest installed SDK, including a new major version. Do not suggest a pin as a precaution; do report a change that breaks on a specific SDK.
- A speedup that a change note leaves out because the pull request measured no clear gain from it, or didn't measure it. Notes name only speedups a user could measure.
- That the guidance server's tools are marked `ReadOnly` although some can download a package into NuGet's cache, by design: a cache is not the person's work, and the tools are marked `OpenWorld` for the download.

## Org review preferences

These are defaults a reviewer weighs, never a checklist in place of its own review.

- The change solves the stated problem at its cause, with the simplest change that does.
- The premise the change rests on holds; a convention copied without its reason is worth questioning.
- Weigh deleting over adding: unused code and speculative options are usually worth raising.
