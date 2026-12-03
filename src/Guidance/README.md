# Stock Indicators guidance MCP server

A local [MCP](https://modelcontextprotocol.io) server that lets your coding agent, such as Claude Code or GitHub Copilot, answer questions about [FacioQuo.Stock.Indicators](https://www.nuget.org/packages/FacioQuo.Stock.Indicators) for the version your project restores. It doesn't rely on the latest release or on what the agent remembers. It covers the catalog, method signatures, parameters, validation, results, warmup, C# examples, migration notes, and the guides to setup, indicator styles, chaining, custom indicators, and utilities. Each answer names its source.

## Requirements

- The .NET 10 SDK or later, which provides the `dnx` command
- A project that references `FacioQuo.Stock.Indicators`, restored or built at least once

## Add it to your agent

Add an entry to your client's MCP configuration in your repository root. For Claude Code, that is `.mcp.json`:

```json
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

For VS Code, use `.vscode/mcp.json`:

```json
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

Other clients take the same command and arguments. Start the server in your repository root, because it reads only the projects below the folder it starts in. On Windows, if your client can't start `dnx`, use `"command": "dotnet"` with `"dnx"` as the first argument.

To check the setup, ask your agent which Stock Indicators version your project uses. It answers with `get_library_version`.

## Use it

Ask your agent as you code, for example:

- "Which indicators measure volatility?"
- "Add a 14-period RSI to the price feed in `Analysis.cs`."
- "How many bars does MACD need before its values converge?"
- "What changed for `GetSma` when we upgrade from v2?"
- "Should I use a stream hub or a buffer list for live ticks?"

The agent calls these tools for you:

| Tool | Answers |
| ---- | ------- |
| `get_library_version` | The version your project restores and the target frameworks it ships |
| `find_indicators` | That version's indicators, optionally filtered by id or name |
| `describe_indicator` | One indicator: signatures, parameters, validation, results, warmup, examples, and migration notes |
| `read_guide` | The guides: getting started, the Series, Buffer, and Stream styles, chaining, custom indicators, utilities, and migration |

Before a project restores the library, `read_guide` answers from the guides of the server's own release, so your agent can help you set it up.

## Version matching

The server picks the version when it starts, so restart it after a restore or a library upgrade. When your project restores another version than the server's own, it starts the server released with your version, so the documentation it quotes matches the package you build against. The first start for a version downloads that server, which takes longer.

To pin a version, name it and pass `--no-handoff`, then update the pin with each library upgrade:

```json
"args": ["--yes", "FacioQuo.Stock.Indicators.Guidance@3.2.0", "--no-handoff"]
```

Full setup, behavior, and limits: [guidance MCP server](https://dotnet.stockindicators.dev/guide/guidance-server).

## Bundled components

This package bundles these third-party components, each under the MIT License:

- ModelContextProtocol.Core, <https://github.com/modelcontextprotocol/csharp-sdk>
- Microsoft.Extensions.AI.Abstractions, <https://github.com/dotnet/extensions>
- Microsoft.Extensions.DependencyInjection.Abstractions, <https://github.com/dotnet/runtime>
- Microsoft.Extensions.Logging.Abstractions, <https://github.com/dotnet/runtime>
