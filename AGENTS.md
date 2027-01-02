# Stock Indicators for .NET

This repository is the production source for the [FacioQuo.Stock.Indicators](https://www.nuget.org/packages/FacioQuo.Stock.Indicators) NuGet package: financial market technical analysis indicators built for accuracy, performance, and ergonomics.

- Every indicator ships in up to three styles: Series (batch), BufferList (incremental), and StreamHub (real-time).
- The `docs/` folder is the source for [dotnet.stockindicators.dev](https://dotnet.stockindicators.dev).

## Primary directive

Provide financial market developers with mathematically exact, high-performance technical analysis indicators they can depend on in production — so they can build trading and analytics applications with full confidence in numerical correctness.

## Secondary directives

1. Surface every indicator's behavior, limitations, and integration path through clear documentation and ergonomic APIs, so developers can discover and use any indicator without guesswork (not as important as primary)
2. Protect downstream users from silent numerical errors through comprehensive validation, deterministic warmup, and ≥ 98% test coverage — ensuring every deployment succeeds (not as important as #1)
3. Ensure all three indicator styles — Series, Buffer, Stream — produce identical results, so developers can switch between batch and real-time APIs without concern for numerical differences (not as important as #2)

## Operating model

Agents are the primary contributors; humans set direction, make architectural decisions, and review outcomes.

- Infer and proceed autonomously; state the assumptions you made.
- Deliver code, tests, docs, and any change note together in one pass, and run the quality gates before yielding.

[PRINCIPLES.md](docs/PRINCIPLES.md) holds the six project principles and their rationale, [REVIEW.md](REVIEW.md) holds what a pull request review checks, and this file holds the operating rules.

During discovery and planning, read this repository's [Discussions](https://github.com/facioquo/stock-indicators-dotnet/discussions) alongside the roadmap, Issues, and other sources: they hold indicator requests, ideas, and concepts the roadmap does not carry yet, or carries with less detail. Read them only; the community and maintainers post there, not agents.

## Commands

```bash
# Unit tests (excludes regression and integration categories)
dotnet test tests/Library/Tests.Indicators.csproj --no-restore --settings tests/tests.unit.runsettings

# Lint and fix: ESLint, Prettier, markdownlint, then .NET analyzers (pnpm install once, from the repo root)
pnpm run lint:fix
```

The code-completion skill holds the full quality-gate sequence.

## Skills

Skills live in `.agents/skills/`; `.claude/skills` is a tracked symlink to that folder. Load the matching skill before working in its area.

| Skill | Load when |
| ----- | --------- |
| code-completion | Finishing any implementation, bug fix, or refactor |
| documentation | Adding or editing a page on the documentation site |
| indicator-buffer | Implementing or changing a BufferList (`{Name}List`) indicator |
| indicator-catalog | Creating or registering catalog listings (`{Name}.Catalog.cs`) |
| indicator-series | Implementing or changing a Series indicator, or adding any new indicator |
| indicator-stream | Implementing or changing a StreamHub (`{Name}Hub`) indicator |
| markdown | Creating or editing any Markdown file |
| performance-testing | Adding any new indicator, adding benchmarks, or investigating performance regressions |
| testing-standards | Writing or debugging tests |
| vitepress | Changing the docs site's VitePress config, theme, or components |

## Folder guidance

Read a folder's AGENTS.md before working in it:

- [src/AGENTS.md](src/AGENTS.md) — implementation constraints, NaN policy, result and facade conventions
- [src/Common/AGENTS.md](src/Common/AGENTS.md) — streaming, buffer, and catalog framework invariants
- [src/Guidance/AGENTS.md](src/Guidance/AGENTS.md) — the developer guidance MCP server, shipped as its own .NET tool package
- [tests/AGENTS.md](tests/AGENTS.md) — test projects and commands
- [docs/AGENTS.md](docs/AGENTS.md) — documentation site
- [.agents/skills/AGENTS.md](.agents/skills/AGENTS.md) — skill authoring
- [.changes/AGENTS.md](.changes/AGENTS.md) — change notes: what gets one, and the pattern and limit for each kind
- [.github/AGENTS.md](.github/AGENTS.md) — workflows and GitHub configuration

## Tools

- The Roslyn C# language server (enabled through the `dotnet` plugin from the `dotnet/skills` marketplace) loads the repository's projects automatically. Use it for callers, implementations, and resolved types; use text search for literals, naming sweeps, and non-`.cs` files. It reports structure, not whether the code compiles.
  - The plugin starts `roslyn-language-server` with `dotnet dnx`, so it needs the .NET 10 SDK but no separate install. The same plugin adds Microsoft's .NET skills.
- Codacy findings come from Codacy's per-user agent tooling, set up as described in [CONTRIBUTING.md](docs/CONTRIBUTING.md#codacy). .NET and C# guidance comes from the claude.ai Microsoft Learn connector.
- Use the `gh` CLI for workflow runs, pull requests, and issues.

## Pull requests

PR titles follow Conventional Commits: `type: Subject`, ≤ 65 characters, subject starting uppercase — for example `feat: Add RSI indicator`.

Link the Issue or spec a pull request implements in its description.

Add a note in `.changes/` for a change that users of the packages would notice, written for them as [.changes/AGENTS.md](.changes/AGENTS.md) describes. Most pull requests need none.

Types: feat, fix, docs, style, refactor, perf, test, build, ci, chore, revert, plan.

Do not add `Co-authored-by` trailers to commit messages.

## Boundaries

✅ Always run the quality gates (format, build, test, markdownlint) before marking work complete

✅ Always keep Series results as canonical truth — fix Stream or Buffer to match, never the reverse

⚠️ Ask before renaming or removing any public API member — removal is a MAJOR-version change, unless a released version already marks the member `[Obsolete]`, and a rename keeps an `[Obsolete]` shim

⚠️ Ask before adding a `major` change note — it makes the next release a major version

⚠️ Ask before suppressing any compiler or linter warning — treat every warning as an error

🚫 Never implement beyond what was asked — no tests of tests, no docs describing state that does not exist

🚫 Never use the null-forgiving operator (`!`) where a null check, a pattern, `?? throw`, or a nullable annotation works

🚫 Never copy an indicator calculation from another implementation — cite the authoritative reference and implement from it

🚫 Never merge without every quality gate passing, including for "minor" changes

🚫 Never put ephemeral plan-item IDs (e.g. `TC001`, `T203`) in source, tests, comments, commit messages, or PR titles — reference the GitHub Issue instead
