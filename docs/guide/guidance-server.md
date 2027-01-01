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

Restore or build your project before you start your agent, and restart your agent's MCP server after a first restore or a library upgrade: the server reads your version from each project's `obj/project.assets.json` when it starts.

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

The installed server hands off to your version's server just as the `dnx` entry does, so it needn't match your library version. Run `dotnet tool update --global FacioQuo.Stock.Indicators.Guidance` now and then to keep it current. To install it per repository instead, as a [local tool](https://learn.microsoft.com/dotnet/core/tools/local-tools-how-to-use), use `"command": "dotnet"` with `"args": ["tool", "run", "stock-indicators-guidance"]`.

## How it matches your version

The entry names no version and stays the same through library upgrades. It starts the latest server, which starts the server released with your version, through `dotnet dnx` from your own NuGet sources, and hands the session to it.

- **The first start for a version downloads its server**, and your client waits for it. If your client gives up first, raise its MCP startup timeout.
- **When your projects restore different versions**, the latest server answers for each one itself. Pass a tool's `project` argument to pick the project.
- **When your version's server doesn't start within two minutes**, or doesn't exist because your version predates the server, the latest server answers for your version itself. The catalog, signatures, and XML docs still come from your restored package, and documentation pages from another release are reported missing. The server's log line starting `Serving here:` says why; a restart retries.

::: details Pinning a version
If you need your machine to run only a server version you chose, such as under a policy that tools run only at reviewed versions, pin the version as follows. Otherwise, don't: the entry above already answers for the exact version your project restores.

Name your library version and pass `--no-handoff`:

```json
"args": ["dnx", "--yes", "FacioQuo.Stock.Indicators.Guidance@3.2.0", "--no-handoff"]
```

Without a pin, every start first runs the newest server on NuGet, which then hands off to your version's server. A pin runs only the version you name. Update it with each library upgrade: until it matches the version your project restores, that version's documentation pages are reported missing.
:::

## Tools

| Tool | Answers |
| ---- | ------- |
| `get_library_version` | The version your project restores, the target frameworks it ships, and the source commit it was built from |
| `find_indicators` | That version's indicators, one line each, optionally filtered by id or name |
| `describe_indicator` | One indicator for that version: signatures, parameters, validation, results, warmup, examples, and migration notes |
| `read_guide` | That version's guides: getting started, the Series, Buffer, and Stream styles, chaining, custom indicators, utilities, and migration |

Each tool takes an optional `project`: a project file, solution, or folder below the workspace.

## When to use it

Use the server as a version-matched reference when an implementation question depends on library-specific facts: finding an indicator, checking its API or validation, understanding warmup and results, choosing a style, or following migration guidance. Start with `get_library_version` when the restored version or project is unclear, then choose the relevant tool above.

Treat its answers as assistance, not a verdict. The server reads restore metadata, the library package, and versioned documentation; it does not inspect the workspace's implementation files or infer the task's requirements. Check the relevant source, tests, and requirements before recommending or changing code.

## What to expect

- **Read-only.** The tools read only the projects below the folder the server starts in, their restore output, and the restored package, and make no network calls. Only `dnx`, starting a server, reaches your NuGet sources.
- **It runs your package's code.** It loads the restored library assembly to read its catalog, as a build of your project would, and only from NuGet's global packages folder (`.nuget/packages` in your home folder, or the folder `NUGET_PACKAGES` names), so a cloned repository can't plant a package for it to run. If your restore uses another folder, such as one a `globalPackagesFolder` setting names, set `NUGET_PACKAGES` to that folder in the server's environment, for example with an `env` entry in your client's MCP configuration.
- **It reads restore output only from `obj/`.** A moved `BaseIntermediateOutputPath` or the artifacts output layout isn't searched, and the answer says so.
- **It answers these MCP revisions:** `2024-11-05`, `2025-03-26`, `2025-06-18`, `2025-11-25`, and `2026-07-28`.
