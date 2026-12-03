using System.Reflection;
using System.Runtime.CompilerServices;
using FacioQuo.Stock.Indicators.Guidance;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

// stdout carries only MCP JSON-RPC messages, so every log line goes to stderr.
using StderrLoggerFactory loggerFactory = new(Console.Error, LogLevel.Information);

// A server with a docs/ folder beside it serves those pages, read at the commit they were packed from, and makes
// no network calls. One built from source has no pages, and says so in each answer.
IVersionedContent content = (IVersionedContent?)PackedContent.Find(AppContext.BaseDirectory) ?? new UnpackedContent();
using GuidanceTools tools = new(Environment.CurrentDirectory, content);

McpServerOptions options = new() {
    ServerInfo = new Implementation {
        Name = "stock-indicators-guidance",
        Title = "FaciōQuō Stock Indicators developer guidance",
        Version = typeof(GuidanceTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0",
    },
    ServerInstructions = GuidanceTools.Instructions,
    ToolCollection = [],
};

foreach (McpServerTool tool in tools.Create())
{
    options.ToolCollection.Add(tool);
}

using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) => {
    e.Cancel = true;
    stop.Cancel();
};

// The server stops when the client closes stdin, or on Ctrl+C.
StdioServerTransport transport = new(options, loggerFactory);
await using ConfiguredAsyncDisposable disposeTransport = transport.ConfigureAwait(false);
McpServer server = McpServer.Create(transport, options, loggerFactory);
await using ConfiguredAsyncDisposable disposeServer = server.ConfigureAwait(false);

try
{
    await server.RunAsync(stop.Token).ConfigureAwait(false);
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
}
