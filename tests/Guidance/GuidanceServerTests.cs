using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

/// <summary>Runs the real server executable over stdio, as a client launches it from project-level configuration.</summary>
[TestClass]
public sealed class GuidanceServerTests(TestContext testContext) : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly Workspace _workspace = new();

    [TestMethod]
    public async Task Stdio_ProtocolOnStdoutLogsOnStderr_ExitsWhenTheClientDisconnects()
    {
        _workspace.AddProject("App", "3.1.0");
        CancellationToken cancel = testContext.CancellationToken;
        using Process server = Start();
        Task<string> stderr = server.StandardError.ReadToEndAsync(cancel);

        await Send(server, """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""").ConfigureAwait(false);
        await Send(server, """{"jsonrpc":"2.0","method":"notifications/initialized"}""").ConfigureAwait(false);
        await Send(server, """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"get_library_version","arguments":{}}}""").ConfigureAwait(false);

        List<JsonNode> messages = [];

        while (!messages.Exists(static m => (int?)m["id"] == 2))
        {
            string line = await server.StandardOutput.ReadLineAsync(cancel).AsTask().WaitAsync(Patience, cancel).ConfigureAwait(false)
                ?? throw new InvalidOperationException("The server closed stdout before answering.");
            messages.Add(JsonNode.Parse(line) ?? throw new InvalidOperationException($"stdout carried a non-JSON line: {line}"));
        }

        // Closing stdin is how a stdio client disconnects; the server must then exit on its own.
        server.StandardInput.Close();
        await server.WaitForExitAsync(cancel).WaitAsync(Patience, cancel).ConfigureAwait(false);
        string rest = await server.StandardOutput.ReadToEndAsync(cancel).ConfigureAwait(false);

        Assert.AreEqual(0, server.ExitCode);
        foreach (string? version in messages.Select(static m => (string?)m["jsonrpc"]).Concat(rest.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(static line => (string?)JsonNode.Parse(line)?["jsonrpc"])))
        {
            Assert.AreEqual("2.0", version);
        }

        Assert.Contains("resolves FacioQuo.Stock.Indicators 3.1.0", (string?)messages.Single(static m => (int?)m["id"] == 2)["result"]?["content"]?[0]?["text"] ?? string.Empty, StringComparison.Ordinal);
        string log = await stderr.ConfigureAwait(false);
        Assert.Contains("method 'initialize' request handler called", log, StringComparison.Ordinal);
        Assert.Contains(VersionHandoff.ReadyLine, log, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("2024-11-05")]
    [DataRow("2025-03-26")]
    [DataRow("2025-06-18")]
    [DataRow("2025-11-25")]
    [DataRow("2026-07-28")]
    public async Task Connect_PinnedToARevision_NegotiatesItAndAnswers(string revision)
    {
        _workspace.AddProject("App", "3.1.0");
        CancellationToken cancel = testContext.CancellationToken;

        // Setting ProtocolVersion stops the client from falling back to another revision.
        McpClient client = await Connect(Executable, new McpClientOptions { ProtocolVersion = revision }).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable disposeClient = client.ConfigureAwait(false);

        ModelContextProtocol.Protocol.CallToolResult result = await client.CallToolAsync("get_library_version", cancellationToken: cancel).ConfigureAwait(false);

        Assert.AreEqual(revision, client.NegotiatedProtocolVersion);
        Assert.Contains("resolves FacioQuo.Stock.Indicators 3.1.0", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Connect_ServerInfoCarriesWebsiteAndIcons()
    {
        CancellationToken cancel = testContext.CancellationToken;
        McpClient client = await Connect(Executable).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable disposeClient = client.ConfigureAwait(false);

        ModelContextProtocol.Protocol.Implementation? info = client.ServerInfo;
        Assert.IsNotNull(info);
        Assert.AreEqual("stock-indicators-guidance", info.Name);
        Assert.IsFalse(string.IsNullOrWhiteSpace(info.Description));
        Assert.AreEqual("https://dotnet.stockindicators.dev/guide/guidance-server", info.WebsiteUrl);
        Assert.AreEqual("image/png", info.Icons?[0].MimeType);
    }

    [TestMethod]
    public async Task ListTools_MatchesTheBlessedContract()
    {
        CancellationToken cancel = testContext.CancellationToken;
        McpClient client = await Connect(Executable).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable disposeClient = client.ConfigureAwait(false);

        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: cancel).ConfigureAwait(false);
        JsonArray actual = [.. tools.OrderBy(static t => t.Name, StringComparer.Ordinal).Select(static t => JsonSerializer.SerializeToNode(t.ProtocolTool, ModelContextProtocol.McpJsonUtilities.DefaultOptions))];
        string actualText = actual.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n";
        string blessed = Path.Combine(AppContext.BaseDirectory, "Contract", "tools.json");

        if (Environment.GetEnvironmentVariable("BLESS_GUIDANCE_TOOLS") == "1")
        {
            await File.WriteAllTextAsync(Path.Combine(SourceFolder(), "Contract", "tools.json"), actualText, cancel).ConfigureAwait(false);
            Assert.Fail("Tool contract re-blessed. Re-run without BLESS_GUIDANCE_TOOLS and review the diff.");
        }

        Assert.IsTrue(File.Exists(blessed), "Contract/tools.json is missing: run with BLESS_GUIDANCE_TOOLS=1 once.");
        Assert.AreEqual((await File.ReadAllTextAsync(blessed, cancel).ConfigureAwait(false)).ReplaceLineEndings("\n"), actualText);
        Assert.AreEqual(GuidanceTools.Instructions, client.ServerInstructions);

        // Claude Code cuts longer instructions and descriptions off.
        Assert.IsLessThanOrEqualTo(2048, GuidanceTools.Instructions.Length);

        // A client may drop the instructions, so each description has to say which library it serves.
        foreach (McpClientTool tool in tools)
        {
            Assert.Contains("FacioQuo.Stock.Indicators", tool.Description, StringComparison.Ordinal);
        }
    }

    [TestMethod]
    public async Task DescribeIndicator_PagesPackedBesideTheServer_AreReadFromThePack()
    {
        _workspace.AddProject("App", "3.1.0");
        string folder = Directory.CreateTempSubdirectory("guidance-packed-server-").FullName;

        try
        {
            // A copy of the server with pages packed beside it, as a released server carries them.
            foreach (string file in Directory.EnumerateFiles(ServerFolder, "*", SearchOption.AllDirectories))
            {
                string copy = Path.Combine(folder, Path.GetRelativePath(ServerFolder, file));
                new FileInfo(copy).Directory?.Create();
                File.Copy(file, copy);
            }

            Directory.CreateDirectory(Path.Combine(folder, "docs", "indicators"));
            await File.WriteAllTextAsync(Path.Combine(folder, "docs", "source.json"),
                $$"""{ "repository": "https://github.com/facioquo/stock-indicators-dotnet", "commit": "{{TwoVersions.NewCommit}}" }""", testContext.CancellationToken).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(folder, "docs", "indicators", "stoch.md"), "```csharp\npacked.ToStoch();\n```", testContext.CancellationToken).ConfigureAwait(false);

            string packed = await Call(Path.Combine(folder, Path.GetFileName(Executable)), "describe_indicator", new Dictionary<string, object?> { ["id"] = "STOCH" }).ConfigureAwait(false);
            string unpacked = await Call(Executable, "get_library_version", []).ConfigureAwait(false);

            Assert.Contains("packed.ToStoch();", packed, StringComparison.Ordinal);
            Assert.Contains("was built from, packed with this server", packed, StringComparison.Ordinal);
            Assert.Contains("its documentation pages are not packed with this server", unpacked, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void Server_NeverReferencesTheLibrary()
    {
        // The server only ever loads a consumer's own restored package into a separate load context, so the library
        // must not reach it as a reference, and neither may a hosting stack it has no use for.
        string[] forbidden = ["FacioQuo.Stock.Indicators", "ModelContextProtocol.AspNetCore"];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        Queue<AssemblyName> pending = new([typeof(GuidanceTools).Assembly.GetName()]);

        while (pending.TryDequeue(out AssemblyName? name))
        {
            if (name.Name is null || !seen.Add(name.Name))
            {
                continue;
            }

            foreach (AssemblyName reference in Assembly.Load(name).GetReferencedAssemblies())
            {
                pending.Enqueue(reference);
            }
        }

        Assert.IsFalse(seen.Overlaps(forbidden), string.Join(", ", seen.Intersect(forbidden, StringComparer.OrdinalIgnoreCase)));
        Assert.Contains("stock-indicators-guidance", seen);
    }

    public void Dispose() => _workspace.Dispose();

    private static string ServerFolder => Path.GetFullPath(
        typeof(GuidanceServerTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(static a => a.Key == "GuidanceServerFolder").Value
        ?? throw new InvalidOperationException("The test project sets no GuidanceServerFolder."));

    private static string Executable => Path.Combine(
        ServerFolder,
        OperatingSystem.IsWindows() ? "stock-indicators-guidance.exe" : "stock-indicators-guidance");

    private Process Start() => Process.Start(new ProcessStartInfo(Executable) {
        WorkingDirectory = _workspace.Root,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
    }) ?? throw new InvalidOperationException("The server did not start.");

    private async Task<string> Call(string executable, string tool, Dictionary<string, object?> arguments)
    {
        CancellationToken cancel = testContext.CancellationToken;
        McpClient client = await Connect(executable).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable disposeClient = client.ConfigureAwait(false);

        ModelContextProtocol.Protocol.CallToolResult result = await client.CallToolAsync(tool, arguments, cancellationToken: cancel).ConfigureAwait(false);
        return Text(result);
    }

    private Task<McpClient> Connect(string executable, McpClientOptions? options = null)
        => McpClient.CreateAsync(
            new StdioClientTransport(new StdioClientTransportOptions {
                Name = "stock-indicators-guidance",
                Command = executable,
                WorkingDirectory = _workspace.Root,
            }),
            options,
            cancellationToken: testContext.CancellationToken);

    private static string Text(ModelContextProtocol.Protocol.CallToolResult result)
        => string.Join('\n', result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(static b => b.Text));

    private static async Task Send(Process server, string message)
    {
        await server.StandardInput.WriteLineAsync(message).ConfigureAwait(false);
        await server.StandardInput.FlushAsync().ConfigureAwait(false);
    }

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(path, ".."));
}
