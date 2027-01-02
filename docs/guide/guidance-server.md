---
title: Guidance MCP server for coding agents
description: Run the developer guidance MCP server with dotnet dnx, so your coding agent answers from the exact library version your project restores.
---

# Guidance MCP server for coding agents

`FacioQuo.Stock.Indicators.Guidance` is a local [MCP](https://modelcontextprotocol.io) server that lets coding agents such as Claude Code and GitHub Copilot answer questions about the library from the documentation of the version your project restores, not from what the agent remembers: signatures, parameters, validation, results, warmup, C# examples, migration notes, and the guides. Each answer names its source.

## Add it to your agent

The server needs the .NET 10 SDK or later, which provides the `dotnet dnx` command. For Claude Code, GitHub Copilot in VS Code, and the GitHub Copilot CLI, add it to `.mcp.json` at your repository root:

```json
{
  "mcpServers": {
    "stock-indicators-guidance": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["dnx", "--yes", "FacioQuo.Stock.Indicators.Guidance"]
    }
  }
}
```

- **Other MCP clients** take the same command and arguments in their own configuration format. The server reads only the projects below the folder it starts in, so start it in your repository root; a client with a user-level configuration needs a working-folder setting such as `cwd`.
- **Keep `--yes`.** It lets `dnx` download the tool without a prompt, which an agent's client can't answer.
- **Run it through `dotnet`.** `dotnet` is on your `PATH` wherever the SDK is installed; a bare `dnx` command is a script on Windows that some clients can't start.

Restore or build your project first: the server reads your version from each project's `obj/project.assets.json` each time your agent asks, so a library upgrade needs no restart.

To check the setup, ask your agent to call `get_library_version`. It answers with the library version your project restores.

### Visual Studio

Visual Studio reads `.mcp.json` beside your solution, with a top-level `servers` key in place of `mcpServers`:

```json
{
  "servers": {
    "stock-indicators-guidance": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["dnx", "--yes", "FacioQuo.Stock.Indicators.Guidance"]
    }
  }
}
```

Add the file to Solution Items so it travels with the solution; see [Use MCP servers in Visual Studio](https://learn.microsoft.com/visualstudio/ide/mcp-servers).

### Install it as a .NET tool

`dnx` downloads the server when it starts, so there's nothing to install. If you'd rather have an installed command, install the server as a global tool:

```bash
dotnet tool install --global FacioQuo.Stock.Indicators.Guidance
```

Then use `stock-indicators-guidance` as the entry's command, with no arguments:

```json
"command": "stock-indicators-guidance",
"args": []
```

The installed server answers for any library version, just as the `dnx` entry does, so it needn't match yours. Run `dotnet tool update --global FacioQuo.Stock.Indicators.Guidance` now and then to keep it current. To install it per repository instead, as a [local tool](https://learn.microsoft.com/dotnet/core/tools/local-tools-how-to-use), use `"command": "dotnet"` with `"args": ["tool", "run", "stock-indicators-guidance"]`.

## How it matches your version

The entry names no version and stays the same through library upgrades. It runs the latest server, so you always have the newest tools, and each answer comes from the version your project restores: the catalog, signatures, and XML docs from your restored package, and the documentation pages from the server package released with that version.

- **The first question about a version downloads its pages**, with `dotnet package download`, which needs the .NET SDK 10.0.200 or later, from the NuGet sources in your user or machine settings into your NuGet packages folder. A `nuget.config` in the repository isn't used, so a cloned repository can't choose where the package comes from. If your feed is set up only there, add it to your user settings. Only the pages in that package are read; nothing in it runs. If the download takes more than 30 seconds, the answer says the pages are still downloading, and the next question finds them.
- **When your projects restore different versions**, pass a tool's `project` argument to pick the project. Each one is answered from its own version's pages.
- **When your version's pages can't be downloaded**, or don't exist because your version is older than 3.1.1, the answer reports them missing and never fills them from another release. Nothing is downloaded when your NuGet packages folder is inside the workspace, unless the workspace also holds your home folder; pages already in the packages folder are still read. Restart the server to retry a failed download.

::: details Pinning a version
If you need your machine to run only a server version you chose, such as under a policy that tools run only at reviewed versions, name that version and pass `--no-handoff`, which also stops the server from downloading other versions' pages:

```json
"args": ["dnx", "--yes", "FacioQuo.Stock.Indicators.Guidance@3.2.0", "--no-handoff"]
```

Update the pin with each library upgrade: until it matches the version your project restores, that version's documentation pages are reported missing unless their package is already in your NuGet packages folder. Otherwise, don't pin: the entry above already answers for the exact version your project restores.
:::

## Tools

| Tool | Answers |
| ---- | ------- |
| `get_library_version` | The version your project restores, the target frameworks it ships, and the source commit it was built from |
| `find_indicators` | That version's indicators, one line each, or the ones that match a name or purpose, such as "trend strength" |
| `describe_indicator` | One indicator for that version, by id or by its method or type name in your code: what it measures, signatures, parameters, validation, results, warmup, repainting and other limits, examples by style, and migration notes, for all styles or just one |
| `compare_versions` | What changed between the version your project restores and an older or newer one on your machine: removed and changed members, newly obsolete ones, parameter ranges, new indicators, and the newer version's release notes, for versions after 3.2.0 |
| `read_guide` | That version's guides: best practices (in versions after 3.2.0), getting started, the Series, Buffer, and Stream styles, chaining, custom indicators, utilities, and migration |

Each tool takes an optional `project`: a project file, solution, or folder below the workspace.

## Ask your agent

Ask as you work; your agent reads your code and calls the tools it needs:

- "What guidance do you have for improving `SignalEngine.cs`?"
- "Why does my MACD code throw on a null result?"
- "Which indicators measure trend strength, and which one fits here?"
- "What changed since the version I upgraded from, and does it affect this project?"
- "Should I use a stream hub or a buffer list for live ticks?"

If your agent answers without calling the server, name it in your question, or add this line to your repository's `AGENTS.md` or `CLAUDE.md`:

```markdown
Before you write, review, or debug code that uses FacioQuo.Stock.Indicators, call the stock-indicators-guidance MCP tools.
```

## What to expect

- **Read-only.** The tools read only the projects below the folder the server starts in, their restore output, and the restored package, and change none of them. Only two things reach your NuGet sources: `dnx` starting a server, and the download of another version's pages.
- **It runs your package's code.** It loads the restored library assembly to read its catalog, as a build of your project would, and only from NuGet's global packages folder (`.nuget/packages` in your home folder, or the folder `NUGET_PACKAGES` names), so a cloned repository can't plant a package for it to run. If your restore uses another folder, such as one a `globalPackagesFolder` setting names, set `NUGET_PACKAGES` to that folder in the server's environment, for example with an `env` entry in your client's MCP configuration.
- **It reads restore output only from `obj/`.** A moved `BaseIntermediateOutputPath` or the artifacts output layout isn't searched, and the answer says so.
- **It answers these MCP revisions:** `2024-11-05`, `2025-03-26`, `2025-06-18`, `2025-11-25`, and `2026-07-28`.
