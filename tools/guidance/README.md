# Guidance server checks

Node.js scripts that check the developer guidance server from a consumer's side, against the packages this repository packs: the library and the server's tool package, `FacioQuo.Stock.Indicators.Guidance`, which packing the library packs beside it. They need the .NET 11 SDK and Node.js 22.18 or later on `PATH` and install no packages. The `Test guidance server` workflow runs them.

| Script | Checks |
| ------ | ------ |
| `pack.ts` | Builds the library once and packs it into `feed/` as two local versions with the server, and a third without it |
| `smoke.ts` | `dnx` starts the server from the sample's `.mcp.json` entry, and it answers for the project's version: run as that version, handed off from another version, with `--no-handoff`, for a version without a server, in a workspace with two versions, and with the network blocked |
| `verify-package.ts` | The library package carries the library alone, and the server package's server reports the package version, its pages name the build commit, and reports the package size, warning above a 1 MB guideline |

```bash
node tools/guidance/pack.ts
node tools/guidance/smoke.ts --no-pack
```

`smoke.ts` packs on its own without `--no-pack`. The local versions (`99.0.0-local.*`) restore only into packages folders beside each scratch copy, never into the NuGet cache other projects share.

`sample/` is the consumer project the scripts copy, with the portable `mcpServers` `.mcp.json` entry used by Claude Code, GitHub Copilot in VS Code, and the Copilot CLI. Visual Studio's full IDE uses a different top-level `servers` schema; see the [guidance server setup](../../docs/guide/guidance-server.md).
