using ModelContextProtocol.Protocol;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class GuidanceToolsTests : IDisposable
{
    private readonly TestContext _testContext;

    private readonly Workspace _workspace = new();
    private readonly FakeContent _content = new();

    public GuidanceToolsTests(TestContext testContext)
    {
        _testContext = testContext;
        _content.Add(TwoVersions.NewCommit, "docs/indicators/stoch.md", "```csharp\nnew.ToStoch();\n```");
    }

    [TestMethod]
    public async Task GetLibraryVersion_OneProject_ReportsItsVersionAndSource()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.GetLibraryVersion(cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreNotEqual(true, result.IsError);
        Assert.Contains("App/App.csproj resolves FacioQuo.Stock.Indicators 3.1.0", Text(result).Replace('\\', '/'), StringComparison.Ordinal);
        Assert.Contains("built from facioquo/stock-indicators-dotnet@246bedb", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task FindIndicators_PackagesFolderInsideTheWorkspace_LoadsNothingFromIt()
    {
        // A repository can commit restore assets that point at a package it planted beside them.
        string planted = Path.Combine(_workspace.Root, "planted");
        CopyFolder(TwoVersions.PackageFolder("3.1.0"), Path.Combine(planted, "facioquo.stock.indicators", "3.1.0"));
        _workspace.AddProject("App", "3.1.0", packagesRoot: planted);
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.FindIndicators(cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.Contains("outside NuGet's global packages folder, so the server won't load code from it", Text(result), StringComparison.Ordinal);
        Assert.DoesNotContain(
            assembly => !assembly.IsDynamic && assembly.Location.StartsWith(planted, StringComparison.OrdinalIgnoreCase),
            System.Runtime.Loader.AssemblyLoadContext.All.SelectMany(context => context.Assemblies),
            "An assembly was loaded from the planted packages folder.");
    }

    [TestMethod]
    public async Task GetLibraryVersion_PagesPackedForAnotherRelease_AnswersAndSaysThePagesAreMissing()
    {
        string server = Directory.CreateTempSubdirectory("guidance-server-").FullName;

        try
        {
            Directory.CreateDirectory(Path.Combine(server, "docs", "indicators"));
            await File.WriteAllTextAsync(Path.Combine(server, "docs", "source.json"),
                $$"""{ "repository": "https://github.com/facioquo/stock-indicators-dotnet", "commit": "{{TwoVersions.NewCommit}}" }""", _testContext.CancellationToken).ConfigureAwait(false);
            _workspace.AddProject("App", "3.0.4");
            PackedContent? packed = PackedContent.Find(server);
            Assert.IsNotNull(packed);
            using GuidanceTools tools = new(_workspace.Root, packed);

            CallToolResult result = await tools.GetLibraryVersion(cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

            Assert.AreNotEqual(true, result.IsError);
            Assert.Contains("resolves FacioQuo.Stock.Indicators 3.0.4", Text(result), StringComparison.Ordinal);
            Assert.Contains("its documentation pages are not packed with this server, which carries another release's pages.", Text(result), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(server, recursive: true);
        }
    }

    [TestMethod]
    public async Task GetLibraryVersion_TwoProjectsOnDifferentVersions_AnswersWithoutAnError()
    {
        _workspace.AddProject("Old", "3.0.4");
        _workspace.AddProject("New", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.GetLibraryVersion(cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreNotEqual(true, result.IsError);
        Assert.Contains("Projects resolve different FacioQuo.Stock.Indicators versions", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task FindIndicators_TwoProjectsOnDifferentVersions_AsksWhichProject()
    {
        _workspace.AddProject("Old", "3.0.4");
        _workspace.AddProject("New", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.FindIndicators(cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.Contains("Projects resolve different FacioQuo.Stock.Indicators versions", Text(result), StringComparison.Ordinal);
        Assert.EndsWith("Pass `project` naming one of these projects to answer for its version.", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task FindIndicators_EachProject_AnswersForItsOwnVersion()
    {
        _workspace.AddProject("Old", "3.0.4");
        _workspace.AddProject("New", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        string old = Text(await tools.FindIndicators("PLUS", "Old", cancellationToken: _testContext.CancellationToken).ConfigureAwait(false));
        string current = Text(await tools.FindIndicators("PLUS", "New", cancellationToken: _testContext.CancellationToken).ConfigureAwait(false));

        Assert.Contains("lists no indicator matching \"PLUS\"", old, StringComparison.Ordinal);
        Assert.Contains("- PLUS-SERIES:", current, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeIndicator_ReadsThatVersionsPages()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.DescribeIndicator(" STOCH ", cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.StartsWith("# STOCH in FacioQuo.Stock.Indicators 3.1.0", Text(result), StringComparison.Ordinal);
        Assert.Contains("new.ToStoch();", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("rsi")]
    [DataRow("ToRsi")]
    [DataRow("GetRsi")]
    [DataRow("RsiHub")]
    [DataRow("ToRsiList")]
    [DataRow("RsiResult")]
    [DataRow("torsi")]
    [DataRow("rsihub")]
    public async Task DescribeIndicator_NameFromCode_DescribesItsIndicator(string name)
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.DescribeIndicator(name, cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.StartsWith("# RSI in FacioQuo.Stock.Indicators 3.1.0", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeIndicator_MethodSharedByIndicators_ListsTheirIds()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.DescribeIndicator("ToDividedBy", cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.Contains("names several indicators in FacioQuo.Stock.Indicators 3.1.0: DIVIDED-BY, DIVIDED-BY-SERIES.", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("Relative Strength Index", "Indicators whose id, name, or category contains it: RSI")]
    [DataRow("NOPE", "catalog. Call find_indicators to list the ids")]
    public async Task DescribeIndicator_UnknownId_PointsToFindIndicators(string id, string expected)
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.DescribeIndicator(id, cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.StartsWith($"\"{id}\" is not an indicator id in FacioQuo.Stock.Indicators 3.1.0's catalog.", Text(result), StringComparison.Ordinal);
        Assert.Contains(expected, Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("..")]
    [DataRow("../elsewhere")]
    public async Task Tools_ProjectOutsideTheWorkspace_IsRefused(string project)
    {
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.GetLibraryVersion(project, _testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.Contains("is outside the workspace", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Tools_NoProject_SaysWhatToPass()
    {
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.GetLibraryVersion(cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreNotEqual(true, result.IsError);
        Assert.StartsWith("No .NET project was found at", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Tools_AbsoluteProjectInsideTheWorkspace_Answers()
    {
        string app = _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.GetLibraryVersion(app, _testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreNotEqual(true, result.IsError);
        Assert.Contains("resolves FacioQuo.Stock.Indicators 3.1.0", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Tools_SiblingFolderSharingTheWorkspaceNamePrefix_IsRefused()
    {
        string sibling = Directory.CreateDirectory(_workspace.Root + "-sibling").FullName;

        try
        {
            using GuidanceTools tools = new(_workspace.Root, _content);

            CallToolResult result = await tools.GetLibraryVersion(sibling, _testContext.CancellationToken).ConfigureAwait(false);

            Assert.IsTrue(result.IsError);
            Assert.Contains("is outside the workspace", Text(result), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(sibling);
        }
    }

    [TestMethod]
    public async Task Tools_LinkOutOfTheWorkspace_IsRefused()
    {
        string outside = Directory.CreateTempSubdirectory("guidance-outside-").FullName;

        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_workspace.Root, "linked"), outside);
            using GuidanceTools tools = new(_workspace.Root, _content);

            CallToolResult result = await tools.GetLibraryVersion("linked", _testContext.CancellationToken).ConfigureAwait(false);

            Assert.IsTrue(result.IsError);
            Assert.Contains("is outside the workspace", Text(result), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(outside);
        }
    }

    [TestMethod]
    public async Task Tools_ProjectWithAnInvalidPathCharacter_ReturnsTheReason()
    {
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.GetLibraryVersion("bad\0name", _testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.IsNotEmpty(Text(result));
    }

    [TestMethod]
    public async Task Tools_PackageNotInAListedPackagesFolder_SaysToRestore()
    {
        _workspace.AddProject("App", "3.1.0", packagesRoot: Path.Combine(_workspace.Root, "no-packages"));
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.FindIndicators(cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.EndsWith("FacioQuo.Stock.Indicators 3.1.0 is not in any packages folder the restore lists: run `dotnet restore` again.", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Tools_PackageThatFailsToLoad_SaysWhy()
    {
        // Trusted for this test, since any other packages folder is refused before a load.
        string packages = Directory.CreateTempSubdirectory("guidance-packages-").FullName;

        try
        {
            string folder = Directory.CreateDirectory(Path.Combine(packages, "facioquo.stock.indicators", "3.1.0")).FullName;
            await File.WriteAllTextAsync(Path.Combine(folder, "facioquo.stock.indicators.nuspec"), "<package><metadata>", _testContext.CancellationToken).ConfigureAwait(false);
            _workspace.AddProject("App", "3.1.0", packages);
            using GuidanceTools tools = new(_workspace.Root, _content, trustedPackageFolders: [packages]);

            CallToolResult result = await tools.FindIndicators(cancellationToken: _testContext.CancellationToken).ConfigureAwait(false);

            Assert.IsTrue(result.IsError);
            Assert.Contains("FacioQuo.Stock.Indicators 3.1.0 could not be loaded:", Text(result), StringComparison.Ordinal);
            Assert.Contains("is not well-formed XML", Text(result), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(packages, recursive: true);
        }
    }

    [TestMethod]
    public void CompareVersions_NoFrom_UsesTheNewestOlderVersionOnTheMachine()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.CompareVersions();

        Assert.AreNotEqual(true, result.IsError);
        Assert.StartsWith("# FacioQuo.Stock.Indicators 3.0.4 to 3.1.0\n", Text(result), StringComparison.Ordinal);
        Assert.Contains("- PLUS-SERIES: ", Text(result), StringComparison.Ordinal);
        Assert.DoesNotContain("migration/v3", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void CompareVersions_TheRestoredVersion_SaysThereIsNothingToCompare()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.CompareVersions("3.1.0");

        Assert.IsTrue(result.IsError);
        Assert.Contains("already restores FacioQuo.Stock.Indicators 3.1.0", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void CompareVersions_NewerVersion_ShowsWhatUpgradingWouldChange()
    {
        _workspace.AddProject("App", "3.0.4");
        using GuidanceTools tools = new(_workspace.Root, _content);

        string text = Text(tools.CompareVersions("3.1.0"));

        Assert.StartsWith("# FacioQuo.Stock.Indicators 3.0.4 to 3.1.0\n", text, StringComparison.Ordinal);
        Assert.IsGreaterThan(text.IndexOf("## New indicators", StringComparison.Ordinal), text.IndexOf("- PLUS-SERIES: ", StringComparison.Ordinal));
    }

    [TestMethod]
    public void CompareVersions_Query_KeepsMatchingNamesOnly()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        string text = Text(tools.CompareVersions("3.0.4", "PLUS"));

        Assert.Contains("- PLUS-SERIES: ", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MINUS-SERIES", text, StringComparison.Ordinal);
    }

    [TestMethod]
    public void CompareVersions_VersionNotOnTheMachine_SaysHowToGetIt()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.CompareVersions("2.9.9");

        Assert.IsTrue(result.IsError);
        Assert.StartsWith("FacioQuo.Stock.Indicators 2.9.9 is not on this machine to compare with", Text(result), StringComparison.Ordinal);
        Assert.Contains("3.0.4", Text(result), StringComparison.Ordinal);
        Assert.Contains("dotnet package download", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Tools_SecondCallForOneProject_ReusesTheLoadedPackage()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        string first = Text(await tools.FindIndicators("RSI", cancellationToken: _testContext.CancellationToken).ConfigureAwait(false));
        string second = Text(await tools.FindIndicators("RSI", "App", cancellationToken: _testContext.CancellationToken).ConfigureAwait(false));

        Assert.AreEqual(first, second);
        Assert.AreEqual(1, tools.LoadedCount);
    }

    public void Dispose() => _workspace.Dispose();

    private static void CopyFolder(string source, string destination)
    {
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(destination, Path.GetRelativePath(source, file));
            new FileInfo(copy).Directory?.Create();
            File.Copy(file, copy);
        }
    }

    private static string Text(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(static c => c.Text));
}
