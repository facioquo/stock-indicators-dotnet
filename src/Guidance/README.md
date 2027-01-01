# Stock Indicators guidance MCP server

A local [MCP](https://modelcontextprotocol.io) server that lets your coding agent, such as Claude Code or GitHub Copilot, answer questions about [FacioQuo.Stock.Indicators](https://www.nuget.org/packages/FacioQuo.Stock.Indicators) from the documentation of the version your project restores, not from what the agent remembers.

## Requirements

- The .NET 10 SDK or later, which provides the `dotnet dnx` command
- A project that references `FacioQuo.Stock.Indicators`, restored or built at least once

## Add it to your agent

Add it to `.mcp.json` in your repository root, which Claude Code, GitHub Copilot in VS Code, and the GitHub Copilot CLI all read:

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

Visual Studio reads the same entry under a top-level `servers` key instead of `mcpServers`. Other clients take the same command and arguments, started in your repository root.

Prefer an installed command? Run `dotnet tool install --global FacioQuo.Stock.Indicators.Guidance`, then use `"command": "stock-indicators-guidance"` with no arguments.

Restart your agent's MCP server after a first restore or a library upgrade. The entry stays the same.

To check the setup, ask your agent which Stock Indicators version your project uses.

## Use it

Use it as a version-matched reference when a question depends on indicator APIs, validation, warmup, result meaning, style selection, or migration. It assists implementation and review; it does not inspect workspace source files or replace checking the relevant code, tests, and requirements.

Ask your agent as you code, for example:

- "Which indicators measure volatility?"
- "Add a 14-period RSI to the price feed in `Analysis.cs`."
- "How many bars does MACD need before its values converge?"
- "What changed for `GetSma` when we upgrade from v2?"
- "Should I use a stream hub or a buffer list for live ticks?"

Full setup, tools, and limits: [guidance MCP server](https://dotnet.stockindicators.dev/guide/guidance-server). The library itself: [Stock Indicators for .NET](https://github.com/facioquo/stock-indicators-dotnet#readme).
