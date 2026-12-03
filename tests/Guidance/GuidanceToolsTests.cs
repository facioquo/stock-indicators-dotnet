using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class GuidanceToolsTests : IDisposable
{
    public TestContext TestContext { get; set; } = null!;

    private readonly Workspace _workspace = new();
    private readonly FakeContent _content = new();

    public GuidanceToolsTests() =>
        _content.Add(TwoVersions.NewCommit, "docs/indicators/stoch.md", "```csharp\nnew.ToStoch();\n```");

    [TestMethod]
    public void GetLibraryVersion_OneProject_ReportsItsVersionAndSource()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.GetLibraryVersion();

        Assert.AreNotEqual(true, result.IsError);
        Assert.Contains("App/App.csproj resolves FacioQuo.Stock.Indicators 3.1.0", Text(result).Replace('\\', '/'), StringComparison.Ordinal);
        Assert.Contains("built from facioquo/stock-indicators-dotnet@246bedb", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void FindIndicators_PackagesFolderInsideTheWorkspace_LoadsNothingFromIt()
    {
        // A repository can commit restore assets that point at a package it planted beside them.
        string planted = Path.Combine(_workspace.Root, "planted");
        CopyFolder(TwoVersions.PackageFolder("3.1.0"), Path.Combine(planted, "facioquo.stock.indicators", "3.1.0"));
        _workspace.AddProject("App", "3.1.0", packagesRoot: planted);
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.FindIndicators();

        Assert.IsTrue(result.IsError);
        Assert.Contains("outside NuGet's global packages folder, so the server won't load code from it", Text(result), StringComparison.Ordinal);
        Assert.DoesNotContain(
            assembly => !assembly.IsDynamic && assembly.Location.StartsWith(planted, StringComparison.OrdinalIgnoreCase),
            System.Runtime.Loader.AssemblyLoadContext.All.SelectMany(context => context.Assemblies),
            "An assembly was loaded from the planted packages folder.");
    }

    [TestMethod]
    public void GetLibraryVersion_TwoProjectsOnDifferentVersions_AnswersWithoutAnError()
    {
        _workspace.AddProject("Old", "3.0.4");
        _workspace.AddProject("New", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.GetLibraryVersion();

        Assert.AreNotEqual(true, result.IsError);
        Assert.Contains("Projects resolve different FacioQuo.Stock.Indicators versions", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void FindIndicators_TwoProjectsOnDifferentVersions_AsksWhichProject()
    {
        _workspace.AddProject("Old", "3.0.4");
        _workspace.AddProject("New", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.FindIndicators();

        Assert.IsTrue(result.IsError);
        Assert.Contains("Projects resolve different FacioQuo.Stock.Indicators versions", Text(result), StringComparison.Ordinal);
        Assert.EndsWith("Pass `project` naming one of these projects to answer for its version.", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void FindIndicators_EachProject_AnswersForItsOwnVersion()
    {
        _workspace.AddProject("Old", "3.0.4");
        _workspace.AddProject("New", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        string old = Text(tools.FindIndicators("PLUS", "Old"));
        string current = Text(tools.FindIndicators("PLUS", "New"));

        Assert.Contains("lists no indicator matching \"PLUS\"", old, StringComparison.Ordinal);
        Assert.Contains("- PLUS-SERIES:", current, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeIndicator_ReadsThatVersionsPages()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.DescribeIndicator(" STOCH ", cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.StartsWith("# STOCH in FacioQuo.Stock.Indicators 3.1.0", Text(result), StringComparison.Ordinal);
        Assert.Contains("new.ToStoch();", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("Relative Strength Index", "Indicators whose id or name contains it: RSI")]
    [DataRow("NOPE", "catalog. Call find_indicators to list the ids")]
    public async Task DescribeIndicator_UnknownId_PointsToFindIndicators(string id, string expected)
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = await tools.DescribeIndicator(id, cancellationToken: TestContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(result.IsError);
        Assert.StartsWith($"\"{id}\" is not an indicator id in FacioQuo.Stock.Indicators 3.1.0's catalog.", Text(result), StringComparison.Ordinal);
        Assert.Contains(expected, Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("3.1.0")]
    [DataRow("3.1")]
    public void Tools_ShippedServer_AnswersForTheVersionItShippedIn(string shippedIn)
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content, shippedIn);

        CallToolResult result = tools.FindIndicators("PLUS");

        Assert.AreNotEqual(true, result.IsError);
        Assert.Contains("- PLUS-SERIES:", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void Tools_ShippedServer_ProjectOnAnotherVersion_SaysSoInsteadOfAnswering()
    {
        string app = _workspace.AddProject("App", "3.0.4");
        string staged = Path.Combine(app, "obj", "stock-indicators-guidance", "stock-indicators-guidance.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
        File.WriteAllText(staged, string.Empty);
        using GuidanceTools tools = new(_workspace.Root, _content, "3.1.0");

        CallToolResult result = tools.FindIndicators();

        Assert.IsTrue(result.IsError);
        Assert.Contains("resolves FacioQuo.Stock.Indicators 3.0.4", Text(result), StringComparison.Ordinal);
        Assert.Contains("This server shipped in FacioQuo.Stock.Indicators 3.1.0, not 3.0.4", Text(result), StringComparison.Ordinal);
        Assert.Contains($"`dotnet exec \"{staged}\"`", Text(result), StringComparison.Ordinal);
        Assert.AreEqual(0, tools.LoadedCount);
    }

    [TestMethod]
    public void Tools_ShippedServer_ProjectOnAnotherVersionWithNoServerOfItsOwn_NamesNoServer()
    {
        _workspace.AddProject("App", "3.0.4");
        using GuidanceTools tools = new(_workspace.Root, _content, "3.1.0");

        CallToolResult result = tools.FindIndicators();

        Assert.IsTrue(result.IsError);
        Assert.DoesNotContain("dotnet exec", Text(result), StringComparison.Ordinal);
        Assert.EndsWith("the server the project's build stages instead.", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void Tools_ShippedServer_ProjectsOnDifferentVersions_AsksForAProjectOnItsVersion()
    {
        string staged = Path.Combine(_workspace.AddProject("Old", "3.0.4"), "obj", "stock-indicators-guidance", "stock-indicators-guidance.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
        File.WriteAllText(staged, string.Empty);
        _workspace.AddProject("New", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content, "3.1.0");

        string mixed = Text(tools.GetLibraryVersion());
        CallToolResult old = tools.GetLibraryVersion("Old");
        CallToolResult current = tools.GetLibraryVersion("New");

        Assert.Contains("Projects resolve different FacioQuo.Stock.Indicators versions", mixed, StringComparison.Ordinal);
        Assert.Contains("answers only for a project that resolves 3.1.0", mixed, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(_workspace.Root, "Old", "obj", "stock-indicators-guidance"), mixed, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.Combine(_workspace.Root, "New", "obj"), mixed, StringComparison.Ordinal);
        Assert.IsTrue(old.IsError);
        Assert.Contains("not 3.0.4", Text(old), StringComparison.Ordinal);
        Assert.AreNotEqual(true, current.IsError);
        Assert.Contains("resolves FacioQuo.Stock.Indicators 3.1.0", Text(current), StringComparison.Ordinal);
    }

    [TestMethod]
    public void Tools_ShippedServer_EveryProjectIncludesItsVersion_NamesNoOtherServer()
    {
        // One project that resolves both versions, one per target framework, has no other server to name.
        string folder = _workspace.AddProject("Both", "3.1.0");
        string packages = JsonEncodedText.Encode(TwoVersions.PackageRoot).ToString();
        File.WriteAllText(Path.Combine(folder, "obj", "project.assets.json"), $$"""
            {
              "targets": {
                "net10.0": { "FacioQuo.Stock.Indicators/3.1.0": { "type": "package" } },
                "net9.0": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package" } }
              },
              "libraries": {
                "FacioQuo.Stock.Indicators/3.1.0": { "type": "package", "path": "facioquo.stock.indicators/3.1.0" },
                "FacioQuo.Stock.Indicators/3.0.4": { "type": "package", "path": "facioquo.stock.indicators/3.0.4" }
              },
              "packageFolders": { "{{packages}}": {} },
              "project": {
                "frameworks": {
                  "net10.0": { "dependencies": { "FacioQuo.Stock.Indicators": { "target": "Package", "version": "[3.1.0, )" } } },
                  "net9.0": { "dependencies": { "FacioQuo.Stock.Indicators": { "target": "Package", "version": "[3.0.4, )" } } }
                }
              }
            }
            """);
        using GuidanceTools tools = new(_workspace.Root, _content, "3.1.0");

        string text = Text(tools.GetLibraryVersion());

        Assert.Contains("answers only for a project that resolves 3.1.0", text, StringComparison.Ordinal);
        Assert.EndsWith("build stages instead.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet exec", text, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("..")]
    [DataRow("../elsewhere")]
    public void Tools_ProjectOutsideTheWorkspace_IsRefused(string project)
    {
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.GetLibraryVersion(project);

        Assert.IsTrue(result.IsError);
        Assert.Contains("is outside the workspace", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void Tools_NoProject_SaysWhatToPass()
    {
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.GetLibraryVersion();

        Assert.AreNotEqual(true, result.IsError);
        Assert.StartsWith("No .NET project was found at", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void Tools_AbsoluteProjectInsideTheWorkspace_Answers()
    {
        string app = _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.GetLibraryVersion(app);

        Assert.AreNotEqual(true, result.IsError);
        Assert.Contains("resolves FacioQuo.Stock.Indicators 3.1.0", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void Tools_SiblingFolderSharingTheWorkspaceNamePrefix_IsRefused()
    {
        string sibling = Directory.CreateDirectory(_workspace.Root + "-sibling").FullName;

        try
        {
            using GuidanceTools tools = new(_workspace.Root, _content);

            CallToolResult result = tools.GetLibraryVersion(sibling);

            Assert.IsTrue(result.IsError);
            Assert.Contains("is outside the workspace", Text(result), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(sibling);
        }
    }

    [TestMethod]
    public void Tools_LinkOutOfTheWorkspace_IsRefused()
    {
        string outside = Directory.CreateTempSubdirectory("guidance-outside-").FullName;

        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_workspace.Root, "linked"), outside);
            using GuidanceTools tools = new(_workspace.Root, _content);

            CallToolResult result = tools.GetLibraryVersion("linked");

            Assert.IsTrue(result.IsError);
            Assert.Contains("is outside the workspace", Text(result), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(outside);
        }
    }

    [TestMethod]
    public void Tools_ProjectWithAnInvalidPathCharacter_ReturnsTheReason()
    {
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.GetLibraryVersion("bad\0name");

        Assert.IsTrue(result.IsError);
        Assert.IsNotEmpty(Text(result));
    }

    [TestMethod]
    public void Tools_PackageNotInAListedPackagesFolder_SaysToRestore()
    {
        _workspace.AddProject("App", "3.1.0", packagesRoot: Path.Combine(_workspace.Root, "no-packages"));
        using GuidanceTools tools = new(_workspace.Root, _content);

        CallToolResult result = tools.FindIndicators();

        Assert.IsTrue(result.IsError);
        Assert.EndsWith("FacioQuo.Stock.Indicators 3.1.0 is not in any packages folder the restore lists: run `dotnet restore` again.", Text(result), StringComparison.Ordinal);
    }

    [TestMethod]
    public void Tools_PackageThatFailsToLoad_SaysWhy()
    {
        // Trusted for this test, since any other packages folder is refused before a load.
        string packages = Directory.CreateTempSubdirectory("guidance-packages-").FullName;

        try
        {
            string folder = Directory.CreateDirectory(Path.Combine(packages, "facioquo.stock.indicators", "3.1.0")).FullName;
            File.WriteAllText(Path.Combine(folder, "facioquo.stock.indicators.nuspec"), "<package><metadata>");
            _workspace.AddProject("App", "3.1.0", packages);
            using GuidanceTools tools = new(_workspace.Root, _content, trustedPackageFolders: [packages]);

            CallToolResult result = tools.FindIndicators();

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
    public void Tools_SecondCallForOneProject_ReusesTheLoadedPackage()
    {
        _workspace.AddProject("App", "3.1.0");
        using GuidanceTools tools = new(_workspace.Root, _content);

        string first = Text(tools.FindIndicators("RSI"));
        string second = Text(tools.FindIndicators("RSI", "App"));

        Assert.AreEqual(first, second);
        Assert.AreEqual(1, tools.LoadedCount);
    }

    public void Dispose() => _workspace.Dispose();

    private static void CopyFolder(string source, string destination)
    {
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    private static string Text(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
}
