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
PackedContent? packed = PackedContent.Find(AppContext.BaseDirectory);
string version = typeof(GuidanceTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) => {
    e.Cancel = true;
    stop.Cancel();
};

// A released server hands the session to the one released with the version the workspace resolves, so its pages
// match; if that one can't start, it answers here and reports those pages missing.
if (VersionHandoff.Target(Environment.CurrentDirectory, version, packed is not null, args,
        Environment.GetEnvironmentVariable(VersionHandoff.NoHandoffVariable)) is { } handoff)
{
    Stream stdin = Console.OpenStandardInput();
    await using ConfiguredAsyncDisposable disposeStdin = stdin.ConfigureAwait(false);
    Stream stdout = Console.OpenStandardOutput();
    await using ConfiguredAsyncDisposable disposeStdout = stdout.ConfigureAwait(false);

    try
    {
        if (await VersionHandoff.RunAsync(handoff, TimeSpan.FromMinutes(2), stdin, stdout, Console.Error, stop.Token).ConfigureAwait(false) is { } exitCode)
        {
            return exitCode;
        }
    }
    catch (OperationCanceledException) when (stop.IsCancellationRequested)
    {
        return 0;
    }
}

IVersionedContent content = (IVersionedContent?)packed ?? new UnpackedContent();
using GuidanceTools tools = new(Environment.CurrentDirectory, content);

McpServerOptions options = new() {
    ServerInfo = new Implementation {
        Name = "stock-indicators-guidance",
        Title = "FaciōQuō Stock Indicators developer guidance",
        Version = version,
        Description = "Answers questions about FacioQuo.Stock.Indicators for the version a project restores.",
        WebsiteUrl = "https://dotnet.stockindicators.dev/guide/guidance-server",
        // PNG first: clients that show icons must support PNG, while SVG is optional.
        Icons = [
            new() { Source = "https://dotnet.stockindicators.dev/assets/logo.png", MimeType = "image/png", Sizes = ["512x512"] },
            new() { Source = "https://dotnet.stockindicators.dev/assets/logo.svg", MimeType = "image/svg+xml", Sizes = ["any"] },
        ],
    },
    ServerInstructions = GuidanceTools.Instructions,
    ToolCollection = [],
};

foreach (McpServerTool tool in tools.Create())
{
    options.ToolCollection.Add(tool);
}

// The server stops when the client closes stdin, or on Ctrl+C.
StdioServerTransport transport = new(options, loggerFactory);
await using ConfiguredAsyncDisposable disposeTransport = transport.ConfigureAwait(false);
McpServer server = McpServer.Create(transport, options, loggerFactory);
await using ConfiguredAsyncDisposable disposeServer = server.ConfigureAwait(false);

// A server that started this one relays requests once it reads this line.
await Console.Error.WriteLineAsync(VersionHandoff.ReadyLine).ConfigureAwait(false);

try
{
    await server.RunAsync(stop.Token).ConfigureAwait(false);
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
}

return 0;
