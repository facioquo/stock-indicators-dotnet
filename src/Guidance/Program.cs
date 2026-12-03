using System.Reflection;
using System.Runtime.CompilerServices;
using FacioQuo.Stock.Indicators.Guidance;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

// stdout carries only MCP JSON-RPC messages, so every log line goes to stderr.
using StderrLoggerFactory loggerFactory = new(Console.Error, LogLevel.Information);

// Present only in a server packed into a library package, which then answers only for that version.
string? shippedIn = typeof(GuidanceTools).Assembly
    .GetCustomAttributes<AssemblyMetadataAttribute>()
    .FirstOrDefault(a => a.Key == "ShippedInLibraryVersion")?.Value;

// A server packed into a library package carries that version's documentation pages and makes no network calls.
// One built from source has no pages, and says so in each answer.
IVersionedContent content = (IVersionedContent?)PackedContent.Find(AppContext.BaseDirectory) ?? new UnpackedContent();
using GuidanceTools tools = new(Environment.CurrentDirectory, content, shippedIn);

McpServerOptions options = new() {
    ServerInfo = new Implementation {
        Name = "stock-indicators-guidance",
        Title = "FaciōQuō Stock Indicators developer guidance",
        Version = shippedIn ?? "0.0.0",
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
