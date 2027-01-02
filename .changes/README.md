# Change notes

One small file in `unreleased/` for each change that users of the packages would notice, written in the pull request that makes the change. At release time [Changie](https://changie.dev) turns them into the GitHub release's text, which both packages carry. `.changie.yaml` holds its settings.

## Add a note

```bash
pnpm exec changie new --interactive=false --kind fix --body "RSI is \`null\` while prices haven't changed since the start of the series."
```

Leave out the options to be asked for each value. The command writes a file with a name of its own, so pull requests don't conflict. A note is plain YAML, so you can also edit it or write it by hand:

```yaml
kind: fix
body: >-
  RSI is `null` while prices haven't changed since the start of the series (#2696).
time: 2027-01-02T00:00:00Z
```

| Kind | Use for | Next version, at least |
| ---- | ------- | ---------------------- |
| `breaking` | Something users must change or check in their code to upgrade, including a removed `[Obsolete]` member or a break in an experimental API | Minor |
| `major` | A break that [the project's rules](../docs/PRINCIPLES.md) keep for a major version: outside experimental APIs, a removed public member that no released version marks `[Obsolete]`, or a formula, parameter, or default that worked as documented and now differs | Major |
| `feature` | Something new to use | Minor |
| `guidance` | Any change to the guidance server alone | Minor |
| `fix` | Values or behavior that didn't match the documentation, and now do | Patch |
| `performance` | A speedup users can measure | Patch |

End the text with the pull request's number once it has one.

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

1. While notes wait on `main` or a version branch, the `Prepare release` workflow keeps a pull request open that shows the next version and its text. It updates itself as notes are added. For a major version it is a draft that says so in its title, and GitHub can't merge it until you approve the major version by marking it ready for review.
2. Merge that pull request when you want to release. It deletes the notes, keeps the text in `.changes/<version>.md`, and saves it as a draft GitHub release, with GitHub's list of new contributors added.
3. Edit the draft: merge related notes, drop any the reader above doesn't need, and put what matters most to them first. Then publish it under the same version, which deploys the packages. A draft you delete comes back with the next push.

If you publish a stable release that wasn't prepared this way, or while notes are still waiting, its deployment stops before anything reaches nuget.org. Delete that release and its tag, then:

- If you published a prepared draft under another version, run the `Prepare release` workflow from the Actions tab. It saves the draft again. Publish it under its own version before you merge another `Prepare release` pull request.
- Otherwise, if a `Prepare release` pull request is open, continue at step 2.
- If none is open, add a change note first, which opens the pull request.

For a preview release, skip these steps and leave the notes where they are. The final release's text then covers everything since the last stable version.

The version files tell Changie which version came last. GitHub Releases is the only published changelog, so don't run `changie merge`, which would write a `CHANGELOG.md`.
