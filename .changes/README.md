# Change notes

One small file for each change that users of the packages would notice, written in the pull request that makes the change. At release time the notes become the GitHub release's text, which both packages carry.

## Add a note

Name the file for the change, such as `read-only-settings.md`. A name of its own keeps pull requests from conflicting.

```markdown
---
type: breaking
bump: major
---

**Buffer list and stream hub settings are read-only.** Set them through the constructor, not an object initializer.
```

| Field | Values |
| ----- | ------ |
| `type` | `feature`, `breaking`, `fix`, `performance`, or `guidance` for a change to the guidance server alone |
| `bump` | `major`, `minor`, or `patch`: the smallest version change this needs |

## Who reads it

The reader is a developer who uses the packages and is deciding whether to upgrade. They don't know this repository, its internals, or its pull requests.

Write a note only when that reader would do something differently or see something different: code that stops compiling, values that change, a problem they could have hit, something new they can use, or a speedup they could measure. When in doubt, leave it out, with one exception: code that stops compiling and calculated values that change always get a note, however rare. These never do:

- Tests, refactoring, builds, CI, tooling, and repository or contributor documentation
- Fixes to something not yet released; edit that change's note instead
- Other changes too small or rare for anyone to notice or act on

Then write one to three plain sentences. Say that the sausage is now available, never how it is made:

- Start with what changed for the reader, and say what to do about it when there is something to do.
- Name only what they can use or see: public types, methods, parameters, indicators, and results. Leave out internal types, how the code changed, and why the work was done.
- For changed values, name the indicators and say when the values differ.

| Instead of | Write |
| ---------- | ----- |
| Moved `SmaList` from `Queue<double>` to `RollingWindow<double>` | Faster buffer lists: SMA and WMA |
| Guarded the zero average gain and loss in the RSI kernel | RSI is `null` while prices haven't changed since the start of the series |

## Use the notes in a release

1. Draft the GitHub release from the notes, under `### New features`, `### Breaking changes`, `### Fixes`, `### Performance`, and `### Guidance server`. Merge related notes, drop any the reader above doesn't need, and put what matters most to them first.
2. Add the pull request number to each note that doesn't already name one. `git log --diff-filter=A --format=%s -- .changes/<file>` prints the commit that added it, whose title ends with the number.
3. Check the version: it moves by at least the largest `bump`.
4. Delete the notes in a pull request and merge it, then publish the release from that commit.

GitHub Releases is the only published changelog, so the repository keeps no `CHANGELOG.md`.
