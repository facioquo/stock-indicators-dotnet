# Stock Indicators guidance MCP server

A local MCP server that answers a coding agent's questions about [FacioQuo.Stock.Indicators](https://www.nuget.org/packages/FacioQuo.Stock.Indicators) for the version your project restores: the catalog, method signatures, parameters, validation, results, warmup, examples, and migration notes.

It needs the .NET 10 SDK or later. Add it to your MCP client, such as Claude Code's `.mcp.json` in your repository root:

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

Other clients, such as VS Code, take the same command and arguments; start the server in your repository root. On Windows, if your client can't start `dnx`, use `"command": "dotnet"` with `"dnx"` as the first argument.

The server reads the version from your project's `obj/project.assets.json`, so restore or build the project first, and restart the server after a restore or a library upgrade. When that version differs from the server's own, it starts the server released with that version, so the documentation it quotes matches the package you build against.

Setup, tools, and limits: [guidance MCP server](https://dotnet.stockindicators.dev/guide/guidance-server).

## Bundled components

The tool package bundles these third-party components, each under the MIT License:

- ModelContextProtocol.Core, <https://github.com/modelcontextprotocol/csharp-sdk>
- Microsoft.Extensions.AI.Abstractions, <https://github.com/dotnet/extensions>
- Microsoft.Extensions.DependencyInjection.Abstractions, <https://github.com/dotnet/runtime>
- Microsoft.Extensions.Logging.Abstractions, <https://github.com/dotnet/runtime>
