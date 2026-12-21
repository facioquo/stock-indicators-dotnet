# Markdown tooling in this repository

Use this when changing markdownlint configuration, adding an allowed HTML element, or working out why a file is or is not linted. The tooling is already installed; nothing here needs to be set up per clone.

## Prerequisites

- Node.js and pnpm. `markdownlint-cli2` is a devDependency of the root `package.json`; run `pnpm install` once from the repository root.

## Configuration

| File | Role |
| ---- | ---- |
| `.markdownlint-cli2.jsonc` | Root config: `globs`, `ignores`, `gitignore: true`, and the rule set |
| `docs/.markdownlint-cli2.jsonc` | Overrides for the docs site, including `MD033: false` for Vue components |

Root rule choices that shape authoring:

- `MD004` dash bullets, `MD046` fenced code, `MD055` leading and trailing table pipes. Every rule not set here keeps its markdownlint default.
- `MD013` off — no line-length limit, so never hard-wrap.
- `MD060` `compact` — one space either side of each table pipe and no column padding, so a table never needs realigning; `--fix` rewrites a padded table.
- `MD024` `siblings_only` — duplicate header text is allowed under different parents.
- `MD033` — an explicit allow-list of HTML elements; add an element there only when no Markdown syntax produces it.

Files outside the lint run:

- Anything `.gitignore` excludes.
- The `ignores` list, including `.claude/skills/**` (a symlink to `.agents/skills`, which is linted directly), BenchmarkDotNet artifacts, and `tools/performance/baselines/**`.

Prefer a rule override in `config` to an inline `<!-- markdownlint-disable MD### -->` block; use the inline form only for a narrow case restructuring cannot fix, and close it with the matching `enable`.

## Commands and tasks

| Purpose | Command | VS Code task |
| ------- | ------- | ------------ |
| Lint the repository | `pnpm run lint:md` | `Lint: Markdown (verify)` |
| Fix the repository | `pnpm run lint:md:fix` | `Lint: Markdown (fix)` |
| Lint named files only | `pnpm exec markdownlint-cli2 --no-globs a.md b.md` | none |

CI runs the repository lint, through `pnpm run lint:web`, in the `lint` job of `.github/workflows/ci.yml`.

## Editor integration

- `.vscode/extensions.json` recommends `DavidAnson.vscode-markdownlint` and `EditorConfig.EditorConfig`.
- `.vscode/settings.json` sets the markdownlint extension as the Markdown formatter, with format on save and `source.fixAll.markdownlint` on explicit save.
- `.editorconfig` keeps trailing whitespace in `*.md`.

## Verify

After a configuration change, run `pnpm run lint:md` and confirm zero errors across the repository, then lint one file under `docs/` with `--no-globs` to confirm the docs overrides still apply.
