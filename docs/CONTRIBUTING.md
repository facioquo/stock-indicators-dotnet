---
title: Contributing guidelines
description: >-
  This NuGet package is an open-source project.
  Learn how to contribute issues, fixes, new indicators, new features, or to our discussions.
---


# Contributing guidelines

**Thanks for taking the time to contribute!**

This project is simpler than most, so it's a good place to start contributing to the open source community, even if you're a newbie.

We are accepting these sorts of changes and requests:

- Bug reports and fixes
- Usability improvements
- Documentation updates
- New reputable "by the book" indicators and overlays

We are not accepting things that should be done in your own wrapper code:

- Personal customizations and preferences
- Modified or augmented outputs that are not intrinsic

If you have general interest in contributing, but are not sure where to start, please [contact us](#contact-info) and we can help to find work in an area of interest.

## Reporting bugs and feature requests

If you suspect a problem, please [report a bug Issue](https://github.com/facioquo/stock-indicators-dotnet/issues/new?template=bug_report.yml) with a detailed description of the problem, steps to reproduce, code samples, and any reference materials.  For enhancements, [create a feature Issue](https://github.com/facioquo/stock-indicators-dotnet/issues/new?type=Feature).

Use the [Discussions](https://github.com/facioquo/stock-indicators-dotnet/discussions) area for general ideation and help/usage questions.

## Project management

- Planned work is tracked as [GitHub Issues](https://github.com/facioquo/stock-indicators-dotnet/issues).
- Ideas that aren't ready to be an issue belong in [Discussions](https://github.com/facioquo/stock-indicators-dotnet/discussions).

## Developing

- Read this first: [A Step by Step Guide to Making Your First GitHub Contribution](https://codeburst.io/a-step-by-step-guide-to-making-your-first-github-contribution-5302260a2940).  I also have a discussion [on Forking](https://github.com/facioquo/stock-indicators-dotnet/discussions/503) if you have questions.
- If you want to work on something specific, please mention your intention on the related [Issue](https://github.com/facioquo/stock-indicators-dotnet/issues).  If an Issue does not exist for your contribution, please create one before starting.  This will help us reserve that feature and avoid duplicative efforts.
- If you are adding a new indicator, the easiest way to do this is to copy the folder of an existing indicator and rename everything using the same [naming conventions](https://github.com/facioquo/stock-indicators-dotnet/blob/main/src/AGENTS.md#per-indicator-facade-class) and taxonomy.  All new indicators should include [tests](#testing) and [benchmarks](#performance-benchmarking).
- Do not commingle multiple contributions on different topics.  Please keep changes small and separate.

### Initial setup

The recommended setup uses VS Code with the dev container (automated) or the **Setup: Developer tools** VS Code task to install the developer tools.  For manual setup, run these commands once after cloning:

Install the .NET 11 SDK for local development. The library targets .NET 10 and 11, but the test project defaults to .NET 11; the CI matrix also runs the unit tests on .NET 10. You do not need the .NET 10 SDK for the normal local test workflow.

```bash
dotnet tool restore   # install .NET CLI tools
dotnet restore        # restore NuGet packages
pnpm install          # install Node.js tooling and the docs site; see docs/README.md for package auth
```

### Linting

Run these from the repository root before you submit changes. CI runs the same checks, and a warning fails them.

```bash
pnpm run lint       # ESLint, Prettier, markdownlint, TypeScript type check, then dotnet format
pnpm run lint:fix   # apply ESLint, Prettier, markdownlint, and dotnet format fixes
```

## Testing

- Review the `tests/Library` folder for examples of unit tests.  Just copy one of these.
- New indicators should be tested against manually calculated, proven, accurate results.  It is helpful to include your manual calculations spreadsheet in the appropriate indicator test folder when [submitting changes](#submitting-changes).
- Historical Stock Bars are automatically added to unit test methods.  A `Data.Quotes.xlsx` Excel file is included in the `tests/Library/TestData` folder that is an exact copy of what is used in the unit tests.  Use a copy of this file for your manual calculations to ensure that it is correct.  Do not commit changes to the original file.
- We expect all unit tests to execute successfully and all Errors and Warning resolved before you submit your code.
- Failed builds or unit testing will block acceptance of your Pull Request when submitting changes.

### Codacy

Codacy runs static analysis and coverage checks on every pull request, configured by `.codacy.yml`. CI uploads the unit-test coverage. To see findings before you push, set up Codacy's agent tooling in your user environment. Nothing in this repository installs it:

- **Claude Code**: install the [Codacy Skills](https://docs.codacy.com/codacy-skills/) plugin and the CLIs it uses, then sign in with `codacy login`.
- **Other agents**: add the [Codacy MCP server](https://github.com/codacy/codacy-mcp-server) to your own MCP configuration, with an account token in `CODACY_ACCOUNT_TOKEN`.

Create tokens under Codacy → My account → Access management. Never commit one.

### Regression baseline testing

Regression baselines detect unintended behavioral changes in indicators. Each baseline is a JSON file with expected outputs for standard test data.

```bash
# run all regression baseline tests
dotnet test --filter "TestCategory=Regression"

# regenerate all baselines (locally)
dotnet run --project tools/baselining -- --all

# regenerate specific baseline
dotnet run --project tools/baselining -- --indicator SMA
```

Regenerate baselines after intentional algorithm changes, .NET upgrades, or test data changes. Use the [Regenerate Baselines workflow](https://github.com/facioquo/stock-indicators-dotnet/actions/workflows/regenerate-baselines.yml) for automated regeneration via GitHub Actions.

Explain every changed baseline value in the pull request description; [REVIEW.md](https://github.com/facioquo/stock-indicators-dotnet/blob/main/REVIEW.md) holds what a review checks.

### Performance benchmarking

Timing benchmarks live in `tools/performance` and use [BenchmarkDotNet](https://benchmarkdotnet.org). Run them on your own machine. Time is compared between two builds in one session, never against stored numbers, so a result holds on any machine that passes the session's control check.

Requirements: .NET SDK and [`jq`](https://jqlang.github.io/jq/). Run these from the repository root:

```bash
# Time one indicator in your checkout against where your branch left main (use this in your dev loop)
bash tools/performance/perf.sh spot Ema

# Time a cohort of benchmarks in your checkout against the latest release
bash tools/performance/perf.sh evaluate

# Run the full suite and compare allocations with the committed baselines (~1 hour)
bash tools/performance/perf.sh memory

# Regenerate and replace the committed baselines (~1 hour); review git diff after
bash tools/performance/perf.sh reset
```

Use them this way:

- **Adding an indicator:** add its Series, Buffer, and Stream benchmarks and its manual-harness keyword (the [benchmarking guide](https://github.com/facioquo/stock-indicators-dotnet/blob/main/tools/performance/benchmarking.md) lists the files), then run them once with a raw filter, such as `dotnet run -c Release -- --filter "*Indicators.*Ema*"` from `tools/performance`. A new indicator has no earlier commit to compare with, so `spot` does not apply, and it needs no full-suite run.
- **Changing an indicator's hot path:** run `spot` for that indicator and report its summary in the pull request.
- **Changing shared code, or before a release:** run `evaluate`.
- **Changing what an indicator allocates on purpose:** run `reset` and commit the refreshed baselines with the change that caused them.
- **Large datasets or pruning for one indicator:** run the `ManualTestDirect` harness locally, or the [Test performance (manual)](https://github.com/facioquo/stock-indicators-dotnet/actions/workflows/test-performance-manual.yml) workflow.
- **Comparing Series, Buffer, and Stream styles:** run the `StyleComparison` diagnostic locally, or the [Test performance](https://github.com/facioquo/stock-indicators-dotnet/actions/workflows/test-performance.yml) workflow with the `style-comparison` suite.

Both workflows run only on manual dispatch, and their timings are informational. GitHub runners are too noisy to time a change, so they compare only allocations and never gate a merge.

The [benchmarking guide](https://github.com/facioquo/stock-indicators-dotnet/blob/main/tools/performance/benchmarking.md) covers comparing time between commits, the baseline set, the diagnostics, raw BenchmarkDotNet runs, and allocation checks.

## Documentation

This site uses [VitePress](https://vitepress.dev) with Vue components and Markdown. Our documentation site code is in the `docs` folder. Build the site locally to test that it works properly.

The site renders charts with the `@facioquo/indy-charts` package from GitHub Packages, so installing needs a token with `read:packages` access, stored in your user-level `~/.npmrc` (not the project `.npmrc`):

```bash
# one-time: grant your gh CLI token read:packages access
gh auth refresh --scopes read:packages

# write the registry and token to your user-level ~/.npmrc
pnpm config set @facioquo:registry https://npm.pkg.github.com
pnpm config set "//npm.pkg.github.com/:_authToken" "$(gh auth token)"
```

```bash
# from the docs folder; the site opens at http://localhost:5173/
cd docs
pnpm install
pnpm run docs:dev
```

When adding or updating indicators:

- Add or update the `/docs/indicators/` documentation files.
- Indicator charts render live from the chart API, not from image files:
  - Add `<StockIndicatorChart indicator="Name" />` to the page. Most oscillator pages add `withOverlay` to their first chart.
  - Add the same `Name` as a key in `docs/.vitepress/theme/chart-indicators.ts`. You choose the key (PascalCase, like `Macd` or `AroonOsc`); its `uiid` is the API's own id for the indicator, which can differ (`Aroon` is `AROON UP/DOWN`).
  - Refresh the [chart snapshot](#chart-snapshot).
  - A chart needs the indicator listed in the [facioquo/stock-charts](https://github.com/facioquo/stock-charts) API first; open the change there. Until the API serves it, leave the chart out of the page.
- Other page image assets go in `/docs/.vitepress/public/assets/` and can be optimized to `webp` format using [ImageMagick](https://imagemagick.org) or the [cwebp Encoder CLI](https://developers.google.com/speed/webp/docs/cwebp) and a command like `cwebp -resize 832 0 -q 100 examples.png -o examples-832.webp`

**Local cache cleanup note:** To clear documentation or workspace build caches, run the VS Code task `Clean: All` (or run platform-specific clean tasks). See `.vscode/tasks.json` for exact task names and behavior.

### Accessibility testing

- Use Lighthouse in Chrome, or
- Run the automated task: **Tasks: Run Task** → `Test: Website a11y (axe-core)`, or
- Run it manually: `pnpm run test:a11y` (builds, then scans every sitemap page with axe-core against WCAG 2.1 A/AA; tests the `localhost` build, not production)

Broken-link checking is a separate task, `Test: Website links (htmlproofer)`, or `pnpm run test:links`.

### Chart snapshot

Charts fall back to a snapshot of the chart API committed under `docs/.vitepress/public/data/chart-api/`, so they still render when the API is unreachable. The `Regenerate chart snapshots` workflow regenerates it monthly and opens a pull request; `docs:build` never fetches it.

- Regenerate it by hand with `pnpm run snapshot:charts` after adding a chart to `.vitepress/theme/chart-indicators.ts` or changing the landing overlays.
- `pnpm run test:offline` blocks the API and checks that every chart renders from the snapshot.
- `pnpm run test:charts` and the a11y scan also serve charts from the snapshot, so a chart missing from it fails them too.

## Submitting changes

By submitting changes to this repo you are also acknowledging and agree to the terms in both the [Developer Certificate of Origin (DCO) 1.1](https://developercertificate.org) and the [Apache 2.0 license](https://opensource.org/licenses/Apache-2.0).  These are standard open-source terms and conditions.

When ready, submit a [Pull Request](https://docs.github.com/en/pull-requests) with a clear description of what you've done and why it's important.

If users of the packages would notice your change, [add a change note](https://github.com/facioquo/stock-indicators-dotnet/tree/main/.changes#add-a-note) in the same pull request.

### Pull Request naming convention

Pull Request titles must follow the [Conventional Commits](https://www.conventionalcommits.org) format: `type: Subject` where:

- `type` is one of: feat, fix, docs, style, refactor, perf, test, build, ci, chore, revert, plan (lowercase)
- `Subject` starts with an uppercase letter

Examples: `feat: Add RSI indicator`, `fix: Resolve calculation error in MACD`, `docs: Update API documentation`, `plan: Define technical implementation approach`

Always write a clear log message for your commits. One-line messages are fine for most changes.

After a Pull Request is reviewed, accepted, and _squash_ merged to `main`, we may batch changes before publishing a new package version to the [public NuGet repository](https://www.nuget.org/packages/FacioQuo.Stock.Indicators).  Please be patient with turnaround time.

## Code reviews and admin

If you want to contribute administratively, do code reviews, or provide general user support, we're also currently seeking a few core people to help.  Please [contact us](#contact-info) if interested.

## Standards and guidelines

- [Guiding principles for this project](https://github.com/facioquo/stock-indicators-dotnet/discussions/648)
- [.NET Design Guidelines](https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines)
- [NuGet Best Practices](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/nuget)
- [Semantic Version 2.0](https://semver.org)

## Versioning & deployment

Packages use [semantic versioning](https://semver.org). A release's version is its Git tag. For a stable release prepared from [change notes](https://github.com/facioquo/stock-indicators-dotnet/tree/main/.changes#add-a-note), their kinds decide it. [GitVersion](https://gitversion.net) numbers the CI packages between releases from branch names, commit messages, and Git history.

| Component | Format | Description |
| --------- | --------- | ----------- |
| Major | `x.-.-` | Removed public members that weren't obsolete, and changes to intended calculations or defaults. |
| Minor | `-.x.-` | New features, and smaller breaking changes. |
| Patch | `-.-.x` | Bug fixes, speedups, and breaking changes in APIs marked `[Experimental]`. |
| Suffix | `-label.N` | Pre-release identifier. Automatically set based on branch and build type. |

### Branch-based versioning

GitVersion automatically determines version suffixes based on the branch:

- **main branch**: The current stable line, produces `3.x.x` versions
  - CI builds: `3.0.2-ci.345` (includes build metadata)
  - Production: `3.0.2` (no suffix)
- **v2 branch** (support): Legacy compatibility line, produces stable `2.x.x` maintenance patch versions only (no preview suffix) — accepts security/compatibility fixes, not new features
- **Release branches** (`v4`, `v5`, … matching the next major): Produce `x.x.x-preview.N` versions while the next major version is under development
- **Feature branches**: `x.x.x-{branch-name}.N` (branch name becomes suffix)

### Controlling CI package versions

A tag in a PR's merge commit message sets the version of the CI packages that follow. It doesn't affect a release's version:

- `+semver: major` → increments major version
- `+semver: minor` → increments minor version
- `+semver: patch` → increments patch version (default behavior)
- `+semver: none` → no version increment

Example merge commit: `feat: Add new indicator (+semver: minor)`

### Creating preview releases

Publish a GitHub release by hand from any branch, marked as a pre-release, with a suffix in its tag such as `3.3.0-preview.1`. Any label works (preview, rc, beta, alpha). Change notes stay where they are for the final release.

### Package deployment and tagging

Packages are deployed via two separate GitHub Actions workflows:

#### CI Package deploy (automatic)

**Trigger:** Push to main or `v*` branches

- Published to GitHub Packages only
- Version format: `{Major}.{Minor}.{Patch}-ci.{run_number}`
- Examples: `3.0.2-ci.567` (main), `2.7.2-ci.1234` (v2)
- Idempotent: Each commit gets unique incrementing run number
- No Git tags created

**Workflow:** `.github/workflows/deploy-package-github.yml`

#### Production package deploy (manual)

**Trigger:** Publishing a GitHub Release

- Published to `nuget.org` only
- Version comes directly from release tag (strips 'v' prefix)
- Examples:
  - Tag `3.0.2` → deploys `3.0.2` (stable, from `main`)
  - Tag `2.8.0` → deploys `2.8.0` (stable, from `v2` support branch)
  - Tag `4.0.0-preview.2` → deploys `4.0.0-preview.2` (preview, from a future major-version release branch)
- Published releases: Full deployment to nuget.org
- Manual dry-run: Run the workflow from the Actions tab ("Run workflow") and supply the release tag — build only, no deploy
- Saving a draft release does **not** trigger the workflow
- Git tag already exists (from release creation)
- Both packages, the library and the guidance server, carry the release's text as their release notes:
  - Merge the open "Prepare release" pull request, which saves a draft release from the [change notes](https://github.com/facioquo/stock-indicators-dotnet/tree/main/.changes#use-the-notes-in-a-release), then edit and publish that draft. A stable release that wasn't prepared this way doesn't deploy. The `v2` branch has no change notes, so write its releases by hand.
  - Finish editing the text for users before you publish. It is copied as it is, and later edits don't reach the packages.
  - Keep the `### Guidance server` heading as it is: the server leaves that section out when it quotes the notes for a library upgrade.

**Workflow:** `.github/workflows/deploy-package-nuget.yml`

### Version examples

| Scenario | Trigger | Version | Registry | Notes |
| :------- | :------ | :------ | :------- | :---- |
| CI build | Push to main | `3.0.2-ci.1234` | GitHub Packages | Run 1234 |
| CI build | Push to main | `3.0.2-ci.1235` | GitHub Packages | Run 1235 (next commit) |
| CI build | Push to v2 | `2.7.2-ci.567` | GitHub Packages | Run 567 |
| Production | Release tag `3.0.2` | `3.0.2` | nuget.org | Stable version, main |
| Production | Release tag `2.8.0` | `2.8.0` | nuget.org | Stable maintenance version, v2 |
| Production | Release tag `4.0.0-preview.2` | `4.0.0-preview.2` | nuget.org | Preview version, future major-version release branch |
| Dry-run | Manual run, tag `3.0.2` | `3.0.2` | None (dry-run) | Build only, no deploy |

For technical details, see:

- GitVersion configuration: [`src/gitversion.yml`](https://github.com/facioquo/stock-indicators-dotnet/blob/main/src/gitversion.yml)
- CI workflow: [`deploy-package-github.yml`](https://github.com/facioquo/stock-indicators-dotnet/blob/main/.github/workflows/deploy-package-github.yml)
- Production workflow: [`deploy-package-nuget.yml`](https://github.com/facioquo/stock-indicators-dotnet/blob/main/.github/workflows/deploy-package-nuget.yml)

## License

[![License](https://img.shields.io/badge/License-Apache%202.0-blue.svg)](https://opensource.org/licenses/Apache-2.0)

This repository uses a standard Apache 2.0 open-source license.  It enables open-source community development by protecting the project and contributors from certain legal risks while allowing the widest range of uses, including in closed source software.  Please review the [license](https://opensource.org/licenses/Apache-2.0) before using or contributing to the software.

## Contact info

[Start a new discussion](https://github.com/facioquo/stock-indicators-dotnet/discussions) or [submit an issue](https://github.com/facioquo/stock-indicators-dotnet/issues) if it is publicly relevant.  You can also direct message [@daveskender](https://twitter.com/messages/compose?recipient_id=27475431).

Thanks, Dave Skender
