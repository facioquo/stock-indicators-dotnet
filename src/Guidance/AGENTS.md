# Developer guidance server

This folder holds `stock-indicators-guidance`, a local stdio MCP server that answers a coding agent's questions about `FacioQuo.Stock.Indicators` for the version the consumer's project restores. It ships as its own .NET tool package, `FacioQuo.Stock.Indicators.Guidance`, which consumers run with `dnx`. Packing `src/Indicators.csproj` packs it too, at the library's version and into the same folder, so each release publishes one server per library version. The library package doesn't carry it.

## How it answers

- `ResolvedVersionFinder` reads each project's `obj/project.assets.json` below the path it is given and reports the library version every target framework resolves: a plain `PackageReference`, central package management, a floating version, or the library arriving through a referenced project. Restore output kept outside `obj/` is not searched, and the answer says so.
- `LibraryGuidance` loads the resolved package's assembly into a collectible load context and calls the library's own `Catalog.ToJson`. It reads signatures, parameter text, and exceptions from the package's XML docs, and descriptions, warmup and behavior notes, examples, and migration paragraphs from that version's documentation pages (`PackedContent`). `DocsPage` relies on the pages' `::: series`, `::: buffer`, and `::: stream` containers to tell the styles apart.
- `GuidePages` lists and reads the guide pages at the commit the resolved version was built from. With no project on the library yet, it reads the pages packed with the server, so an agent can help install it.
- Every part of an answer names its source. A part the version lacks is reported missing, never filled from another version.
- The server instructions and each tool's description name the library and say when to call the tool, because an agent decides from that text alone whether to use the server, and some clients drop the instructions. Keep caveats that discourage a call out of both.
- The newest server answers for every version, so a project on an older release gets the current tools. A released server carries its own pages; `ReleasedContent` reads any other version's from the guidance package released with that version, in NuGet's global packages folder, downloading it with `dotnet package download` when it isn't there. Only that package's pages are read; its server never runs.
- Pages packed at another commit are never shown in a version's place: they are reported missing, with the reason.
- `--no-handoff` or `STOCK_INDICATORS_GUIDANCE_NO_HANDOFF` turns downloads off, and a server built from source never downloads. The names, and the ready line on stderr, are older than this behavior: the 3.1.1 and 3.2.0 servers start the server matching the project's version and depend on both, so keep them (`ServerLaunch`).

## Tools

| Tool | Answers |
| ---- | ------- |
| `get_library_version` | The version the workspace's project restores, the target frameworks it ships, and its source commit |
| `find_indicators` | That version's catalog, one line per indicator; a query matches ids, names, categories, and the pages' descriptions by word, so it can name a purpose |
| `describe_indicator` | One indicator for that version, by catalog id or by a method or type name from code: signatures, parameters, validation, results, warmup, behavior and limits, examples, and migration notes, optionally for one style |
| `compare_versions` | What changed between the restored version and an older or newer one in the NuGet packages folder: removed and changed types and members, including protected members and enum values, obsolete members, parameter ranges, new indicators and members, and the newer version's release notes, when its package carries them |
| `read_guide` | That version's guide pages (`docs/guide`, `docs/utilities`, `docs/migration`): a list, or one page with its `<!--@include-->` parts inlined |

The workspace is the folder the client starts the server in. Each tool takes an optional `project` below it; a path outside it is refused. The tool list is held to `tests/Guidance/Contract/tools.json`: after a deliberate change, run the tests once with `BLESS_GUIDANCE_TOOLS=1`, which rewrites that file and fails, then review the diff and run them again.

## Constraints

- **No public API.** Every type is internal, and the server never references the library project.
- **Framework-dependent, untrimmed.** It targets `net10.0` with `RollForward=Major`. `Catalog.ToJson` needs reflection-based JSON, so the server is never trimmed or published as NativeAOT, and it stays out of the library's `IsAotCompatible` build.
- **Read-only, and offline but for one download.** Tools read files below the workspace and the restored package, and change nothing in either. Fetching another version's pages is the one network call: `dotnet package download` runs in the global packages folder, so it uses the NuGet sources in the person's own settings and never a `nuget.config` from the workspace, and adds the package to the global packages folder, as a restore would. Tools that may start it are marked `OpenWorld`. They stay marked `ReadOnly`, because a package cache is not the person's work. Links are resolved before that check, and a project a solution lists outside the workspace is named but not read.
- **Loading a package runs its code**, as building the project would. The package folder must hold the version restore resolved, or for `compare_versions` a version beside it, inside NuGet's global packages folder (`NUGET_PACKAGES`, or `.nuget/packages` in the home folder). The assets file is workspace content that can name any packages folder, so every other folder is refused.
- **stdout carries only JSON-RPC.** Logs go to stderr through `StderrLogger`, which stands in for `Microsoft.Extensions.Logging.Console` to keep the package small.

## Release notes

The library and this server share one release and one set of notes, which the nuget.org deploy workflow puts in both packages. `compare_versions` quotes them from the library package without the `Guidance server` section, so that heading must keep its name.

## MCP Registry

`.mcp/server.json` is the server's entry for the official MCP Registry, packed with the package's version. Its name must match the `mcp-name` line in `README.md`. Packing it publishes nothing: after a release is on nuget.org, an owner of the facioquo organization extracts `.mcp/server.json` from the released package and runs `mcp-publisher publish` on that copy (#2540). The file in this folder holds a placeholder version and must not be published.

## Commands

```bash
dotnet test tests/Guidance/Tests.Guidance.csproj

# try a development build against a restored project
dotnet build src/Guidance
cd path/to/your/project
dotnet exec path/to/src/Guidance/bin/Debug/net10.0/stock-indicators-guidance.dll
```
