# Change notes

One small file for each change that users of the packages would notice, written in the pull request that makes the change. At release time the notes become the GitHub release's text, which both packages carry.

## Add a note

Name the file for the change, such as `read-only-settings.md`. A name of its own keeps pull requests from conflicting.

```markdown
---
type: breaking
bump: minor
---

**Buffer list and stream hub settings are read-only.** Set them through the constructor, not an object initializer.
```

| Field | Values |
| ----- | ------ |
| `type` | `feature`, `breaking`, `fix`, `performance`, or `guidance` for a change to the guidance server alone |
| `bump` | `major`, `minor`, or `patch`: the smallest version change this needs |

- Write one to three sentences for someone who uses the library. Say what changed for them and what to do about it, not how the code changed.
- A change to calculated values names the indicators and when the values differ.
- Changes users can't see, such as tests, refactoring, builds, and documentation, need no note.
- When a later pull request changes something not yet released, edit its note instead of adding another.

## Use the notes in a release

1. Draft the GitHub release from the notes, under `### New features`, `### Breaking changes`, `### Fixes`, `### Performance`, and `### Guidance server`. Merge related notes, and put what matters most to users first.
2. Add each note's pull request number. `git log --diff-filter=A --format=%s -- .changes/<file>` prints the commit that added it, whose title ends with the number.
3. Check the version: it moves by at least the largest `bump`.
4. Delete the notes in a pull request and merge it, then publish the release from that commit.

GitHub Releases is the only published changelog, so the repository keeps no `CHANGELOG.md`.
