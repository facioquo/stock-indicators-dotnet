using ModelContextProtocol.Protocol;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class GuidePagesTests : IDisposable
{
    public TestContext TestContext { get; set; } = null!;

    private readonly Workspace _workspace = new();
    private readonly string _server = Directory.CreateTempSubdirectory("guidance-server-").FullName;

    [TestMethod]
    public async Task ReadGuide_NoPage_ListsEveryPageWithItsTitleAndDescription()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, Pack(TwoVersions.NewCommit));

        string text = Text(await tools.ReadGuide(cancellationToken: TestContext.CancellationToken).ConfigureAwait(false));

        Assert.Contains("- guide/getting-started: Getting started. Install it and run your first indicator\n", text, StringComparison.Ordinal);
        Assert.Contains("- guide/styles: Indicator styles\n", text, StringComparison.Ordinal);
        Assert.Contains("- guide/styles/stream/threading: Stream hub threading\n", text, StringComparison.Ordinal);
        Assert.Contains("- utilities/bars: Bar utilities\n", text, StringComparison.Ordinal);
        Assert.Contains("- migration/v3: Migration from v2 to v3\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("shared/", text, StringComparison.Ordinal);
        Assert.Contains("at facioquo/stock-indicators-dotnet@246bedb, the commit FacioQuo.Stock.Indicators 3.1.0 was built from, packed with this server", text, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("guide/getting-started")]
    [DataRow("getting-started")]
    [DataRow("/guide/getting-started.md")]
    [DataRow("docs/guide/getting-started.md")]
    [DataRow("https://dotnet.stockindicators.dev/guide/getting-started#install")]
    public async Task ReadGuide_Page_ReturnsItWithIncludesInlinedAndNoFrontMatter(string page)
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, Pack(TwoVersions.NewCommit));

        CallToolResult result = await tools.ReadGuide(page, cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreNotEqual(true, result.IsError);
        Assert.StartsWith("# Getting started\n\nInstall it.\n\nPaste this prompt.\n\nRun it.", Text(result), StringComparison.Ordinal);
        Assert.EndsWith("Source: docs/guide/getting-started.md at facioquo/stock-indicators-dotnet@246bedb, the commit FacioQuo.Stock.Indicators 3.1.0 was built from, packed with this server", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ReadGuide_IndexPage_ReadsByItsFolder()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, Pack(TwoVersions.NewCommit));

        string text = Text(await tools.ReadGuide("guide/styles", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false));

        Assert.StartsWith("# Indicator styles", text, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("stream", "\"stream\" is not one guide page id")]
    [DataRow("no-such-page", "\"no-such-page\" is not a guide page id")]
    public async Task ReadGuide_UnknownOrAmbiguousPage_ErrsAndPointsAtTheList(string page, string expected)
    {
        Write("utilities/stream.md", "# Stream utilities");
        Write("guide/styles/stream.md", "# Stream hubs");
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, Pack(TwoVersions.NewCommit));

        CallToolResult result = await tools.ReadGuide(page, cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.Contains(expected, Text(result), StringComparison.Ordinal);
        Assert.Contains("Call read_guide without page to list the ids.", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ReadGuide_IncludeOutsideTheDocs_IsReportedMissing()
    {
        Write("guide/escape.md", "# Escape\n\n<!--@include: ../../../secret.md-->\n");
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, Pack(TwoVersions.NewCommit));

        string text = Text(await tools.ReadGuide("guide/escape", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false));

        Assert.Contains("(The included part ../../../secret.md is missing.)", text, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ReadGuide_PagesPackedForAnotherRelease_SaysThePagesAreMissing()
    {
        _workspace.AddProject("App", "3.0.4");
        using GuidanceTools tools = new(_workspace.Root, Pack(TwoVersions.NewCommit));

        CallToolResult result = await tools.ReadGuide("getting-started", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreNotEqual(true, result.IsError);
        Assert.StartsWith("The guide pages are missing for facioquo/stock-indicators-dotnet@80a1e98, the commit FacioQuo.Stock.Indicators 3.0.4 was built from: they are not packed with this server", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ReadGuide_NoProjectUsesTheLibrary_AnswersFromTheServersOwnRelease()
    {
        using GuidanceTools tools = new(_workspace.Root, Pack(TwoVersions.NewCommit));

        CallToolResult result = await tools.ReadGuide("getting-started", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreNotEqual(true, result.IsError);
        Assert.StartsWith("No project in the workspace restores FacioQuo.Stock.Indicators yet, so these pages are FacioQuo.Stock.Indicators ", Text(result), StringComparison.Ordinal);
        Assert.Contains("# Getting started", Text(result), StringComparison.Ordinal);
        Assert.Contains("at facioquo/stock-indicators-dotnet@246bedb, the commit FacioQuo.Stock.Indicators ", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ReadGuide_NoProjectAndNoPackedPages_SaysWhatToRun()
    {
        using GuidanceTools tools = new(_workspace.Root, new UnpackedContent());

        CallToolResult result = await tools.ReadGuide(cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
    }

    public void Dispose()
    {
        _workspace.Dispose();
        Directory.Delete(_server, recursive: true);
    }

    // A server folder with a few pages packed at commit, laid out as a pack lays them out.
    private PackedContent Pack(string commit)
    {
        Write("source.json", $$"""{ "repository": "https://github.com/facioquo/stock-indicators-dotnet", "commit": "{{commit}}" }""");
        Write("guide/getting-started.md", "---\ntitle: Getting started\ndescription: Install it and run your first indicator.\n---\n\n# Getting started\n\nInstall it.\n\n<!--@include: ../shared/agent-prompt.md-->\n\nRun it.\n");
        Write("guide/styles/index.md", "# Indicator styles\n\nSeries, Buffer, and Stream.\n");
        Write("guide/styles/stream/threading.md", "---\ntitle: Stream hub threading\n---\n\n# Threading\n");
        Write("utilities/bars.md", "---\r\ntitle: Bar utilities\r\n---\r\n\r\n# Bar utilities\r\n");
        Write("migration/v3.md", "---\ntitle: Migration from v2 to v3\n---\n\n# Migration\n");
        Write("shared/agent-prompt.md", "Paste this prompt.\n");
        return new PackedContent(new DirectoryInfo(_server));
    }

    private void Write(string path, string text)
    {
        string file = Path.Combine(_server, "docs", path);

        if (!File.Exists(file))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
        }
    }

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;
}
