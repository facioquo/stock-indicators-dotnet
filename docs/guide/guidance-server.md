---
title: Guidance MCP server for coding agents
description: Run the developer guidance MCP server with dnx, so your coding agent answers from the exact library version your project restores.
---

# Guidance MCP server for coding agents

`FacioQuo.Stock.Indicators.Guidance` is a local [MCP](https://modelcontextprotocol.io) server for coding agents such as Claude Code and GitHub Copilot. It answers questions about the library for the version your project restores, not the latest release or whatever the agent remembers: method signatures, parameters with their defaults and ranges, validation, result properties, warmup and convergence, C# examples, migration notes, and the guides to setup, indicator styles, chaining, custom indicators, and utilities.

Every answer names its source in that version's package or documentation. When the version lacks something, the answer says it's missing rather than filling it in from another version.

The server is a .NET tool package of its own, released with the library at the same version. Library versions released after 3.1.0 each have one. The library package doesn't carry it.

## Add it to your agent

The server needs the .NET 10 SDK or later, whose `dnx` command downloads and runs a .NET tool without installing it. Add an entry to your client's MCP configuration at your repository root:

::: code-group

```json [Claude Code (.mcp.json)]
{
  "mcpServers": {
    "stock-indicators-guidance": {
      "type": "stdio",
      "command": "dnx",
      "args": ["--yes", "FacioQuo.Stock.Indicators.Guidance"]
    }
  }
}
```

```json [VS Code (.vscode/mcp.json)]
{
  "servers": {
    "stock-indicators-guidance": {
      "type": "stdio",
      "command": "dnx",
      "args": ["--yes", "FacioQuo.Stock.Indicators.Guidance"],
      "cwd": "${workspaceFolder}"
    }
  }
}
```

:::

Other MCP clients take the same command and arguments. Start the server in your repository root: it reads only the projects below the folder it starts in, so a client with a user-level configuration needs a working-folder setting such as `cwd`.

`--yes` lets `dnx` download the tool without asking, since an agent's client can't answer the prompt. On Windows, if your client can't start `dnx`, use `"command": "dotnet"` with `"dnx"` as the first argument.

Restore or build your project before you start your agent. The server reads each project's `obj/project.assets.json`, so it can't answer until a restore has run. It picks its version when it starts, so restart it after a first restore or a library upgrade.

To check the setup, ask your agent to call `get_library_version`. It answers with the library version your project restores.

## How it matches your version

Your entry starts the latest server. At start, the server reads the library version your projects restore. When that differs from its own version, it starts the server released with your version through `dotnet dnx`, from your own NuGet sources, and passes the session to it. The documentation it quotes is then the documentation of the package you build against, and the entry never changes when you upgrade the library.

The first start for a version downloads its server, and your client waits for it. If your client gives up first, raise its MCP startup timeout.

The server doesn't hand off when your projects restore different versions, or when you pass `--no-handoff`. To skip the second download and process, pin your version and pass the flag, then change the pin with each library upgrade:

```json
"args": ["--yes", "FacioQuo.Stock.Indicators.Guidance@3.2.0", "--no-handoff"]
```

If your version's server doesn't start within two minutes, or doesn't exist because your version predates it, the latest server answers for your version itself. The library's catalog, signatures, and XML docs still come from your restored package, and the pages it carries from another release are reported missing. Its log line starting `Serving here:` says why, where your client shows the server's output; a restart retries.

## Tools

| Tool | Answers |
| ---- | ------- |
| `get_library_version` | The version your project restores, the target frameworks it ships, and the source commit it was built from |
| `find_indicators` | That version's indicators, one line each, optionally filtered by id or name |
| `describe_indicator` | One indicator for that version: signatures, parameters, validation, results, warmup, examples, and migration notes |
| `read_guide` | That version's guides: getting started, the Series, Buffer, and Stream styles, chaining, custom indicators, utilities, and migration |

Before any project restores the library, `read_guide` answers from the guides of the server's own release, so your agent can help you install it and choose a style.

Each tool takes an optional `project`, a project file, solution, or folder below the workspace, for a workspace whose projects restore different library versions.

## What to expect

- **Read-only.** The tools read only projects below the folder the server starts in, their restore output, and the restored package. The documentation pages ship inside the tool, so tool calls make no network calls. Only `dnx`, starting a server, reaches your NuGet sources.
- **It runs your package's code.** It loads the restored library assembly to read its catalog, as a build of your project would. It loads only the version restore resolved, and only from NuGet's global packages folder (`.nuget/packages` in your home folder, or the folder `NUGET_PACKAGES` names), so a cloned repository can't plant a package for it to run. If your restore uses another folder, such as one a `globalPackagesFolder` setting names, set `NUGET_PACKAGES` to that folder in the server's environment, for example with an `env` entry in your client's MCP configuration.
- **Restore output stays in `obj/`.** A moved `BaseIntermediateOutputPath` or the artifacts output layout isn't searched, and the answer says so.
- **Installing instead.** To run it without `dnx`, install it with `dotnet tool install FacioQuo.Stock.Indicators.Guidance` as a local or global tool and use the `stock-indicators-guidance` command in your entry. An installed server hands off through `dnx` the same way.
