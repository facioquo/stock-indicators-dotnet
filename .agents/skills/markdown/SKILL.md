---
name: markdown
description: Format and lint Markdown in this repository — the authoring rules markdownlint cannot check, such as callout syntax by rendering target, reference form, and line wrapping. Use when creating or editing any .md file, when markdownlint reports errors, or when changing a .markdownlint-cli2.jsonc file.
---

# Markdown authoring

Markdown mechanics only. The writing skill owns the prose, and the documentation skill owns indicator page structure.

## Lint

Run from the repository root; from a subfolder the root `.markdownlint-cli2.jsonc` is not read and unwanted default rules fire. `--no-globs` lints only the paths you pass.

```bash
pnpm exec markdownlint-cli2 --no-globs path/to/file.md --fix
```

The rules are the `.markdownlint-cli2.jsonc` files. Prefer restructuring, then a config override, over an inline `markdownlint-disable` comment.

## What the linter cannot check

- One source line per paragraph, list item, and table cell.
- Sentence case in headers and in bold labels that open a list item.
- A language on every code fence, `plaintext` when none fits.
- Callouts by rendering target:
  - On a docs-site page, VitePress containers (`::: warning`). The build converts them to alerts for the `.md` twins agents read.
  - In Markdown that GitHub renders, GitHub alerts (`> [!WARNING]`); a `:::` container shows as literal text. This includes the files under `docs/` that `srcExclude` in `docs/.vitepress/config.mts` leaves out of the build.
- Vue components only on docs-site pages. Mermaid only in GitHub-rendered files, because the docs site has no Mermaid plugin.
- Files are Markdown links; skills, tools, and agents are named in prose, without `#file:`, `#skill:`, or `#tool:` markers.
- No footer, trailing `---`, or `Last updated:` stamp.
