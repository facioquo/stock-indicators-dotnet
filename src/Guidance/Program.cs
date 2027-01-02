using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using FacioQuo.Stock.Indicators.Guidance;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

// stdout carries only MCP JSON-RPC messages, so every log line goes to stderr.
using StderrLoggerFactory loggerFactory = new(Console.Error, LogLevel.Information);

// The docs/ folder a released server has beside it, read at the commit it was packed from.
PackedContent? packed = PackedContent.Find(AppContext.BaseDirectory);
string version = typeof(GuidanceTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) => {
    e.Cancel = true;
    stop.Cancel();
};

// Downloads stop with the server, or as soon as the client disconnects: a call waiting on one would hold the server open.
using CancellationTokenSource downloads = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);

// A client may end the server with SIGTERM rather than by closing stdin.
using PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context => {
    context.Cancel = true;
    stop.Cancel();
});

// A released server answers for any library version: it reads the pages of other versions from the packages released
// with them. One built from source has no pages, and says so.
ReleasedContent? released = packed is null
    ? null
    : new ReleasedContent(
        packed,
        [.. ResolvedVersionFinder.GlobalPackagesFolders()],
        ServerLaunch.AllowsDownloads(args, Environment.GetEnvironmentVariable(ServerLaunch.NoHandoffVariable))
            ? new PackageDownloader(
                Console.Error,
                TimeSpan.FromMinutes(2),
                PackageDownloader.DotnetPath(Environment.ProcessPath, Environment.GetEnvironmentVariable),
                Environment.CurrentDirectory).DownloadAsync
            : null,
        patience: TimeSpan.FromSeconds(30),
        Console.Error,
        downloads.Token);
IVersionedContent content = (IVersionedContent?)released ?? new UnpackedContent();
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

// The server stops when the client closes stdin, or on Ctrl+C or SIGTERM.
StdioServerTransport transport = new(options, loggerFactory);
await using ConfiguredAsyncDisposable disposeTransport = transport.ConfigureAwait(false);
McpServer server = McpServer.Create(transport, options, loggerFactory);
await using ConfiguredAsyncDisposable disposeServer = server.ConfigureAwait(false);

_ = StopDownloadsOnDisconnectAsync();

await Console.Error.WriteLineAsync(ServerLaunch.ReadyLine).ConfigureAwait(false);

try
{
    await server.RunAsync(stop.Token).ConfigureAwait(false);
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
}
finally
{
    // Canceling doesn't wait for a cancellation already under way, so wait for the downloads themselves to end.
    await downloads.CancelAsync().ConfigureAwait(false);

    if (released is not null)
    {
        await released.FinishAsync().WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }
}

async Task StopDownloadsOnDisconnectAsync()
{
    // The transport completes its messages when stdin closes. Calls already received still get their answers.
    await transport.MessageReader.Completion.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    await downloads.CancelAsync().ConfigureAwait(false);
}
