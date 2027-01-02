# Writing change notes

Each note in `unreleased/` becomes one bullet in the release's text on GitHub and nuget.org. [README.md](README.md) has the command that adds a note, the kinds, and the release steps.

## Who reads it

A developer who uses the packages and is deciding whether to upgrade. They don't know this repository, its pull requests, or how the library calculates anything. Each note answers their three questions, in this order:

1. **Is it mine?** The indicator or API it affects, and the case.
2. **What will I see?** The result, error, or ability that differs.
3. **What do I do?** Only when there is something to do.

## When to write one

Write a note when that reader would do or see something different: code that stops compiling, values that change, a problem they could have hit, something new to use, or a speedup they could measure. Code that stops compiling and calculated values that change always get one, however rare. When in doubt about anything else, leave it out. These never get one:

- Tests, refactoring, builds, CI, tooling, and repository or contributor documentation
- Fixes to something not yet released; edit that change's note instead
- Other changes too small or rare for anyone to notice or act on

## Structure for each kind

Fill in the pattern. Parts in parentheses are optional.

| Kind | Pattern | Limit |
| ---- | ------- | ----- |
| `fix` | `**{Indicator or API}** {what it did wrong} when {case}. Now {what it does}. ({What else changes, or stays the same}.)` | 250 |
| `breaking`, `experimental`, `major` | `**{API or feature}** {what no longer works, or works differently}. {The error or result they will see}. {What to do instead}.` | 500 |
| `feature`, `guidance` | `**{What they can now do, starting with a verb}** ({where, or with which API or tool}). ({What it needs}.)` | 250 |
| `performance` | `**{Indicator or API}** {style} is faster(, {when it matters most}).` | 250 |

The limit counts characters, without the pull request numbers at the end. It is a ceiling, not a target: most fixes fit in 150. `pnpm run lint:notes` checks it, along with the bold opening and the "Now" in a fix.

One note covers one thing a reader would notice. Split a note that needs "also" or a semicolon between indicators, and combine pull requests that fix the same symptom.

### Examples

`fix`:

> **SuperTrend and ATR Trailing Stop** could turn bearish although the price hadn't moved. Now the trend holds until it does (#2782).

`breaking`, with an invented API:

> **`ToExample(bars, 14)`** no longer compiles. The compiler reports that `smoothPeriods` is missing. Pass `3` to keep the same results (#1234).

`feature`:

> **Read what changed in each version** on nuget.org and in your NuGet tools, starting with this one (#2800).

`guidance`:

> **See what an upgrade changes** with `compare_versions`: removed, changed, and obsolete types and members, parameter ranges, and the release notes (#2787).

`performance`:

> **Correlation** series are faster, most of all with a long lookback (#2813).

## Wording

- Use the names a user types or reads on the documentation site: indicators, public types, methods, parameters, and result properties. For a result, name its own property, such as `Rsi`, never the shared `Value`.
- Describe the case by what the user's data or settings look like, such as "when the price hasn't moved" or "with `lookbackPeriods: 1`".
- Leave out the cause and the repair. Words such as rounding, `double`, window state, cache, kernel, and snapshot version mean the note is explaining the library.
- State the exact case. "Values that can't be calculated are now `null`" alarms everyone; "CCI is `null` when every typical price is the same" tells each reader whether it is theirs.
- When values change, say which ones and when. Say what stays the same if readers would worry about it, such as the default settings.
- Never tell a reader to check, review, or be aware of something without saying what to look for and what to do.
- Put the pull request numbers last, in parentheses, once they exist.

| Instead of | Write |
| ---------- | ----- |
| Snapshots are rejected when they hold an indicator that these fixes change | **Saved stream hubs** from version 3.2.0 no longer restore if they include RSI or MFI. `RestoreSnapshot()` throws `InvalidDataException`. Add your full price history to the hub again, then save it |
| MFI values can change where rounding used to decide whether the total rose or fell | **MFI** could count a bar as up or down when its typical price hadn't changed. Now that bar counts as neither |
| Moved `SmaList` from `Queue<double>` to `RollingWindow<double>` | **Buffer lists** are faster for SMA |

## Before you commit

Read the note as someone who has never opened this repository. If they would need the pull request or the source code to know whether it affects them or what to do, rewrite it. Then run `pnpm run lint:notes`.
