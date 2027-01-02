# Change notes

One small file in `unreleased/` for each change that users of the packages would notice, written in the pull request that makes the change. At release time [Changie](https://changie.dev) turns them into the GitHub release's text, which both packages carry. `.changie.yaml` holds its settings.

## Add a note

```bash
pnpm exec changie new --interactive=false --kind fix --body "**RSI** was 100 when the price had never moved. Now it is \`null\` until it does."
```

Leave out the options to be asked for each value. The command writes a file with a name of its own, so pull requests don't conflict. A note is plain YAML, so you can also edit it or write it by hand:

```yaml
kind: fix
body: >-
  **RSI** was 100 when the price had never moved. Now it is `null` until it does (#2696).
time: 2027-01-02T00:00:00Z
```

| Kind | Use for | Next version, at least |
| ---- | ------- | ---------------------- |
| `breaking` | Something users must change or check in their code to upgrade, including a removed `[Obsolete]` member | Minor |
| `experimental` | The same, in an API marked `[Experimental]`, where breaks are expected | Patch |
| `major` | A break that [the project's rules](../docs/PRINCIPLES.md) keep for a major version: outside experimental APIs, a removed public member that no released version marks `[Obsolete]`, or a formula, parameter, or default that worked as documented and now differs | Major |
| `feature` | Something new to use | Minor |
| `guidance` | Any change to the guidance server alone | Minor |
| `fix` | Values or behavior that didn't match the documentation, and now do | Patch |
| `performance` | A speedup users can measure | Patch |

End the text with the pull request's number once it has one. [AGENTS.md](AGENTS.md) says what deserves a note and how to write each kind. `pnpm run lint:notes` checks the length, the bold opening, and the "Now" in a fix.

## Use the notes in a release

1. While notes wait on `main` or a version branch, the `Prepare release` workflow keeps a pull request open that shows the next version and its text. It updates itself as notes are added. For a major version it is a draft that says so in its title, and GitHub can't merge it until you approve the major version by marking it ready for review.
2. Merge that pull request when you want to release. It deletes the notes, keeps the text in `.changes/<version>.md`, and saves it as a draft GitHub release, with GitHub's list of new contributors added.
3. Edit the draft: merge related notes, drop any that [its reader](AGENTS.md#who-reads-it) doesn't need, and put what matters most to them first. Then publish it under the same version, which deploys the packages. A draft you delete comes back with the next push.

If you publish a stable release that wasn't prepared this way, or while notes are still waiting, its deployment stops before anything reaches nuget.org. Delete that release and its tag, then:

- If you published a prepared draft under another version, run the `Prepare release` workflow from the Actions tab. It saves the draft again. Publish it under its own version before you merge another `Prepare release` pull request.
- Otherwise, if a `Prepare release` pull request is open, continue at step 2.
- If none is open, add a change note first, which opens the pull request.

For a preview release, skip these steps and leave the notes where they are. The final release's text then covers everything since the last stable version.

The version files tell Changie which version came last. GitHub Releases is the only published changelog, so don't run `changie merge`, which would write a `CHANGELOG.md`.
