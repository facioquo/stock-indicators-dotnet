using System.Text.Json;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class ResolvedVersionFinderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("guidance-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [TestMethod]
    public void Find_PlainPackageReference_ReportsResolvedVersionAndRange()
    {
        AddProject("Plain", "plain");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        ProjectResolution project = Assert.ContainsSingle(report.Projects);
        Assert.AreEqual(RestoreState.Resolved, project.State);
        Assert.AreEqual(new TargetResolution("net10.0", "3.1.0", "[3.1.0, )", CentrallyManaged: false), Assert.ContainsSingle(project.Targets));
        Assert.AreEqual("3.1.0", report.Version);
        Assert.Contains("resolves FacioQuo.Stock.Indicators 3.1.0 (requested [3.1.0, ))", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_CentralPackageManagement_ReportsCentralPin()
    {
        AddProject("Cpm", "cpm");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(report.Projects).Targets);
        Assert.AreEqual("3.0.4", target.Version);
        Assert.IsTrue(target.CentrallyManaged);
        Assert.Contains("in Directory.Packages.props", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_FloatingVersion_ReportsWhatTheRangeResolvedTo()
    {
        AddProject("Floating", "floating");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(report.Projects).Targets);
        Assert.AreEqual("[3.*, )", target.RequestedRange);
        Assert.AreEqual("3.1.0", target.Version);
    }

    [TestMethod]
    public void Find_TransitiveOnly_ReportsVersionWithoutRequestedRange()
    {
        AddProject("Transitive", "transitive");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(report.Projects).Targets);
        Assert.AreEqual("3.1.0", target.Version);
        Assert.IsNull(target.RequestedRange);
        Assert.Contains("through a project or package it references", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_FolderWithDifferentVersions_NamesEachProjectAndPicksNone()
    {
        AddProject("Plain", "plain");
        AddProject("Cpm", "cpm");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        Assert.IsNull(report.Version);
        Assert.AreSequenceEqual(["3.0.4", "3.1.0"], report.Versions);
        Assert.Contains("different FacioQuo.Stock.Indicators versions", report.Summary, StringComparison.Ordinal);
        Assert.Contains($"- {Path.Combine("Cpm", "Cpm.csproj")}: 3.0.4", report.Summary, StringComparison.Ordinal);
        Assert.Contains($"- {Path.Combine("Plain", "Plain.csproj")}: 3.1.0", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_Slnx_ReadsListedProjectsOnly()
    {
        AddProject(Path.Combine("app", "Plain"), "plain");
        AddProject(Path.Combine("app", "Cpm"), "cpm");
        AddProject("Outside", "floating");
        string solution = Path.Combine(_root, "app", "App.slnx");
        File.WriteAllText(solution, """
            <Solution>
              <Folder Name="/src/">
                <Project Path="Plain/Plain.csproj" />
              </Folder>
              <Project Path="..\Outside\Outside.csproj" />
            </Solution>
            """);

        LibraryVersionReport report = ResolvedVersionFinder.Find(solution);

        Assert.AreSequenceEqual(
            [Path.Combine("..", "Outside", "Outside.csproj"), Path.Combine("Plain", "Plain.csproj")],
            report.Projects.Select(static p => p.ProjectPath).Order(StringComparer.Ordinal));
        Assert.AreEqual("3.1.0", report.Version);
    }

    [TestMethod]
    public void Find_Sln_ReadsListedProjectsAndSkipsSolutionFolders()
    {
        AddProject("Plain", "plain");
        AddProject("Cpm", "cpm");
        string solution = Path.Combine(_root, "App.sln");
        File.WriteAllText(solution, """
            Microsoft Visual Studio Solution File, Format Version 12.00
            Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "src", "src", "{11111111-1111-1111-1111-111111111111}"
            EndProject
            Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Cpm", "Cpm\Cpm.csproj", "{22222222-2222-2222-2222-222222222222}"
            EndProject
            """);

        LibraryVersionReport report = ResolvedVersionFinder.Find(solution);

        Assert.AreEqual(Path.Combine("Cpm", "Cpm.csproj"), Assert.ContainsSingle(report.Projects).ProjectPath);
        Assert.AreEqual("3.0.4", report.Version);
    }

    [TestMethod]
    [DataRow("App.slnx", "<Solution><Project Path=\"Gone/Gone.csproj\" /><Project Path=\"Plain/Plain.csproj\" /></Solution>")]
    [DataRow("App.sln", "Project(\"{9A19103F-16F7-4668-BE54-9A1E7A4F7556}\") = \"Gone\", \"Gone\\Gone.csproj\", \"{3}\"\nProject(\"{9A19103F-16F7-4668-BE54-9A1E7A4F7556}\") = \"Plain\", \"Plain\\Plain.csproj\", \"{4}\"")]
    public void Find_SolutionListsMissingProject_NamesIt(string solutionName, string contents)
    {
        AddProject("Plain", "plain");
        string solution = Path.Combine(_root, solutionName);
        File.WriteAllText(solution, contents);

        LibraryVersionReport report = ResolvedVersionFinder.Find(solution);

        ProjectResolution missing = report.Projects.Single(static p => p.State == RestoreState.Missing);
        Assert.AreEqual(Path.Combine(_root, "Gone", "Gone.csproj"), missing.ProjectFile);
        Assert.AreEqual("3.1.0", report.Version);
        Assert.Contains($"{Path.Combine("Gone", "Gone.csproj")} is listed in the solution but not found", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_SolutionListsOnlyMissingProject_NamesItRatherThanFindingNothing()
    {
        string solution = Path.Combine(_root, "App.slnx");
        File.WriteAllText(solution, "<Solution><Project Path=\"Gone/Gone.csproj\" /></Solution>");

        LibraryVersionReport report = ResolvedVersionFinder.Find(solution);

        Assert.AreEqual(RestoreState.Missing, Assert.ContainsSingle(report.Projects).State);
        Assert.IsNull(report.Version);
        Assert.StartsWith($"{Path.Combine("Gone", "Gone.csproj")} is listed in the solution", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_FileOfAnotherKind_Throws()
    {
        string file = Path.Combine(_root, "Program.cs");
        File.WriteAllText(file, string.Empty);

        Assert.ThrowsExactly<ArgumentException>(() => ResolvedVersionFinder.Find(file));
    }

    [TestMethod]
    public void Find_TargetFrameworksResolvingDifferentVersions_NamesEachTarget()
    {
        AddProject("Multi", "multi");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        ProjectResolution project = Assert.ContainsSingle(report.Projects);
        Assert.AreSequenceEqual(["3.1.0", "3.0.4"], project.Versions);
        Assert.IsNull(report.Version);
        Assert.Contains("(net8.0): 3.0.4", report.Summary, StringComparison.Ordinal);
        Assert.Contains("(net10.0): 3.1.0", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_FolderWithOneSharedVersion_ReportsThatVersion()
    {
        AddProject("Plain", "plain");
        AddProject("Floating", "floating");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        Assert.AreEqual("3.1.0", report.Version);
        Assert.StartsWith("Every project that uses FacioQuo.Stock.Indicators resolves 3.1.0", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_ProjectNotRestored_SaysToRestore()
    {
        AddProject("Fresh", assetsFixture: null);

        LibraryVersionReport report = ResolvedVersionFinder.Find(Path.Combine(_root, "Fresh", "Fresh.csproj"));

        Assert.AreEqual(RestoreState.NotRestored, Assert.ContainsSingle(report.Projects).State);
        Assert.IsNull(report.Version);
        string projectFile = Path.Combine(_root, "Fresh", "Fresh.csproj");
        Assert.AreEqual(
            $"Fresh.csproj has no resolved version in obj/project.assets.json: run `dotnet restore \"{projectFile}\"` and check that it succeeds. A project that keeps its restore output outside obj/ can't be read.",
            report.Summary);
    }

    [TestMethod]
    [DataRow("{ \"targets\": ")]
    [DataRow("[]")]
    [DataRow("{ \"targets\": { \"net10.0\": [] } }")]
    public void Find_UnreadableAssets_TreatsProjectAsNotRestored(string assets)
    {
        AddProjectWithAssets("Broken", assets);
        AddProject("Plain", "plain");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        Assert.AreEqual(RestoreState.NotRestored, report.Projects.Single(static p => p.ProjectPath.StartsWith("Broken", StringComparison.Ordinal)).State);
        Assert.AreEqual("3.1.0", report.Version);
    }

    [TestMethod]
    public void Find_DeclaredButUnresolved_SaysToRestoreNotToAdd()
    {
        AddProject("Declared", "declared");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        Assert.AreEqual(RestoreState.NotRestored, Assert.ContainsSingle(report.Projects).State);
        Assert.Contains("dotnet restore", report.Summary, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet add", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_DeclaredWithNoTargets_TreatsProjectAsNotRestored()
    {
        AddProjectWithAssets("NoTargets", """
            { "project": { "frameworks": { "net10.0": { "dependencies": { "FacioQuo.Stock.Indicators": { "version": "[3.1.0, )" } } } } } }
            """);

        Assert.AreEqual(RestoreState.NotRestored, Assert.ContainsSingle(ResolvedVersionFinder.Find(_root).Projects).State);
    }

    [TestMethod]
    public void Find_RuntimeSpecificTarget_CountsEachFrameworkOnce()
    {
        AddProject("Rid", "rid");

        TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(ResolvedVersionFinder.Find(_root).Projects).Targets);

        Assert.AreEqual("net10.0", target.TargetFramework);
        Assert.AreEqual("3.1.0", target.Version);
    }

    [TestMethod]
    public void Find_DependenciesWithoutTheLibrary_ReportsTransitiveVersion()
    {
        AddProjectWithAssets("OtherDeps", """
            {
              "targets": { "net10.0": { "FacioQuo.Stock.Indicators/3.1.0": { "type": "package" }, "Other/1.0.0": { "type": "package" } } },
              "project": { "frameworks": { "net10.0": { "dependencies": { "Other": { "version": "[1.0.0, )" } } } } }
            }
            """);

        TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(ResolvedVersionFinder.Find(_root).Projects).Targets);

        Assert.AreEqual("3.1.0", target.Version);
        Assert.IsNull(target.RequestedRange);
    }

    [TestMethod]
    public void Find_ProjectWithoutTheLibrary_SaysHowToAddIt()
    {
        AddProject("NotRef", "notref");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        Assert.AreEqual(RestoreState.NotReferenced, Assert.ContainsSingle(report.Projects).State);
        Assert.Contains("does not use FacioQuo.Stock.Indicators", report.Summary, StringComparison.Ordinal);
        Assert.Contains($"dotnet add \"{Path.Combine(_root, "NotRef", "NotRef.csproj")}\" package FacioQuo.Stock.Indicators`", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_MixedStates_ReportsVersionAndWhatTheOthersNeed()
    {
        AddProject("Plain", "plain");
        AddProject("Fresh", assetsFixture: null);
        AddProject("NotRef", "notref");

        string[] lines = ResolvedVersionFinder.Find(_root).Summary.Split('\n');

        Assert.HasCount(3, lines);
        Assert.Contains("resolves FacioQuo.Stock.Indicators 3.1.0", lines[0], StringComparison.Ordinal);
        Assert.Contains("has no resolved version", lines[1], StringComparison.Ordinal);
        Assert.Contains("does not use", lines[2], StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_SkipsBuildOutputAndHiddenFolders()
    {
        AddProject("Plain", "plain");
        AddProject(Path.Combine("Plain", "obj", "Stray"), "cpm");
        AddProject(Path.Combine(".git", "Stray"), "cpm");

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        Assert.AreEqual(Path.Combine("Plain", "Plain.csproj"), Assert.ContainsSingle(report.Projects).ProjectPath);
    }

    [TestMethod]
    public void Find_LinkBackUpTheTree_DoesNotLoop()
    {
        string projectFolder = AddProject("Plain", "plain");
        Directory.CreateSymbolicLink(Path.Combine(projectFolder, "loop"), _root);

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        Assert.ContainsSingle(report.Projects);
    }

    [TestMethod]
    public void Find_FolderWithoutProjects_SaysWhatToPass()
    {
        LibraryVersionReport report = ResolvedVersionFinder.Find(_root);

        Assert.IsEmpty(report.Projects);
        Assert.StartsWith("No .NET project was found at", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow(", \"path\": \"facioquo.stock.indicators/3.0.4\"")]
    [DataRow("")]
    public void Find_PackageInAListedPackagesFolder_ReportsItsFolder(string libraryPath)
    {
        string root = JsonEncodedText.Encode(TwoVersions.PackageRoot).ToString();
        AddProjectWithAssets("Restored", $$"""
            {
              "targets": { "net10.0": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package" } } },
              "libraries": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package"{{libraryPath}} } },
              "packageFolders": { "/nowhere/": {}, "{{root}}": {} }
            }
            """);

        TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(ResolvedVersionFinder.Find(_root).Projects).Targets);

        Assert.AreEqual(TwoVersions.PackageFolder("3.0.4"), target.PackageFolder, ignoreCase: true);
    }

    [TestMethod]
    public void Find_LibraryPathOutsideItsPackagesFolder_ReportsNoFolder()
    {
        Directory.CreateDirectory(Path.Combine(_root, "packages"));
        Directory.CreateDirectory(Path.Combine(_root, "planted"));
        string packages = JsonEncodedText.Encode(Path.Combine(_root, "packages")).ToString();
        string rooted = JsonEncodedText.Encode(TwoVersions.PackageFolder("3.0.4")).ToString();

        foreach (string path in new[] { "../planted", rooted })
        {
            AddProjectWithAssets($"Escape{path.Length}", $$"""
                {
                  "targets": { "net10.0": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package" } } },
                  "libraries": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package", "path": "{{path}}" } },
                  "packageFolders": { "{{packages}}": {} }
                }
                """);
        }

        LibraryVersionReport report = ResolvedVersionFinder.Find(_root, trustedPackageFolders: [Path.Combine(_root, "packages")]);

        Assert.HasCount(2, report.Projects);
        foreach (ProjectResolution project in report.Projects)
        {
            Assert.IsNull(Assert.ContainsSingle(project.Targets).PackageFolder);
        }
    }

    [TestMethod]
    [DataRow(", \"path\": \"facioquo.stock.indicators/3.0.4\"")]
    [DataRow("")]
    public void Find_PackagesFolderInsideTheWorkspace_IsRefused(string libraryPath)
    {
        string planted = Path.Combine(_root, "planted", "facioquo.stock.indicators", "3.0.4");
        Directory.CreateDirectory(planted);
        string packages = JsonEncodedText.Encode(Path.Combine(_root, "planted")).ToString();
        AddProjectWithAssets("Planted", $$"""
            {
              "targets": { "net10.0": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package" } } },
              "libraries": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package"{{libraryPath}} } },
              "packageFolders": { "{{packages}}": {} }
            }
            """);

        TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(ResolvedVersionFinder.Find(_root).Projects).Targets);

        Assert.IsNull(target.PackageFolder);
        Assert.AreEqual(planted, target.RefusedPackageFolder, ignoreCase: true);
    }

    [TestMethod]
    public void Find_PackagesFolderBesideTheWorkspace_IsRefused()
    {
        // An extracted archive or a neighboring checkout can hold a packages folder next to the workspace.
        string beside = Directory.CreateTempSubdirectory("guidance-beside-").FullName;

        try
        {
            string planted = Directory.CreateDirectory(Path.Combine(beside, "facioquo.stock.indicators", "3.0.4")).FullName;
            string packages = JsonEncodedText.Encode(beside).ToString();
            AddProjectWithAssets("Planted", $$"""
                {
                  "targets": { "net10.0": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package" } } },
                  "packageFolders": { "{{packages}}": {} }
                }
                """);

            TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(ResolvedVersionFinder.Find(_root).Projects).Targets);

            Assert.IsNull(target.PackageFolder);
            Assert.AreEqual(planted, target.RefusedPackageFolder, ignoreCase: true);
        }
        finally
        {
            Directory.Delete(beside, recursive: true);
        }
    }

    [TestMethod]
    public void Find_RelativePackagesFolder_ResolvesAgainstTheAssetsFile()
    {
        string package = Directory.CreateDirectory(Path.Combine(_root, "packages", "facioquo.stock.indicators", "3.0.4")).FullName;
        AddProjectWithAssets("Relative", """
            {
              "targets": { "net10.0": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package" } } },
              "packageFolders": { "../../packages": {} }
            }
            """);

        TargetResolution target = Assert.ContainsSingle(Assert.ContainsSingle(
            ResolvedVersionFinder.Find(_root, trustedPackageFolders: [Path.Combine(_root, "packages")]).Projects).Targets);

        Assert.AreEqual(package, target.PackageFolder, ignoreCase: true);
    }

    [TestMethod]
    public void Find_SolutionListsProjectOutsideTheWorkspace_NamesItWithoutReadingIt()
    {
        AddProject(Path.Combine("app", "Plain"), "plain");
        AddProject("Outside", "floating");
        string solution = Path.Combine(_root, "app", "App.slnx");
        File.WriteAllText(solution, """<Solution><Project Path="Plain/Plain.csproj" /><Project Path="..\Outside\Outside.csproj" /></Solution>""");

        LibraryVersionReport report = ResolvedVersionFinder.Find(solution, workspace: Path.Combine(_root, "app"));

        ProjectResolution outside = report.Projects.Single(static p => p.State == RestoreState.OutsideWorkspace);
        Assert.IsEmpty(outside.Targets);
        Assert.AreEqual("3.1.0", report.Version);
        Assert.Contains($"{Path.Combine("..", "Outside", "Outside.csproj")} is listed in the solution but sits outside the workspace", report.Summary, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Find_SolutionListsProjectThroughALinkOutOfTheWorkspace_NamesItWithoutReadingIt()
    {
        AddProject("Outside", "floating");
        string app = Directory.CreateDirectory(Path.Combine(_root, "app")).FullName;
        Directory.CreateSymbolicLink(Path.Combine(app, "linked"), Path.Combine(_root, "Outside"));
        string solution = Path.Combine(app, "App.slnx");
        File.WriteAllText(solution, """<Solution><Project Path="linked/Outside.csproj" /></Solution>""");

        LibraryVersionReport report = ResolvedVersionFinder.Find(solution, workspace: app);

        Assert.AreEqual(RestoreState.OutsideWorkspace, Assert.ContainsSingle(report.Projects).State);
        Assert.IsNull(report.Version);
    }

    [TestMethod]
    public void Find_PackageInNoListedFolder_ReportsNoFolder()
    {
        AddProjectWithAssets("Gone", """
            {
              "targets": { "net10.0": { "FacioQuo.Stock.Indicators/3.0.4": { "type": "package" } } },
              "packageFolders": { "/nowhere/": {} }
            }
            """);

        Assert.IsNull(Assert.ContainsSingle(Assert.ContainsSingle(ResolvedVersionFinder.Find(_root).Projects).Targets).PackageFolder);
    }

    [TestMethod]
    public void Find_MissingPath_Throws() =>
        Assert.ThrowsExactly<FileNotFoundException>(() => ResolvedVersionFinder.Find(Path.Combine(_root, "missing")));

    // Writes {folder}/{name}.csproj and, when given, the fixture as its restore assets.
    private string AddProject(string folder, string? assetsFixture)
    {
        string projectFolder = Path.Combine(_root, folder);
        Directory.CreateDirectory(projectFolder);
        File.WriteAllText(Path.Combine(projectFolder, $"{Path.GetFileName(folder)}.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");

        if (assetsFixture is not null)
        {
            Directory.CreateDirectory(Path.Combine(projectFolder, "obj"));
            File.Copy(
                Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{assetsFixture}.assets.json"),
                Path.Combine(projectFolder, "obj", "project.assets.json"));
        }

        return projectFolder;
    }

    private void AddProjectWithAssets(string folder, string assets)
    {
        string projectFolder = AddProject(folder, assetsFixture: null);
        Directory.CreateDirectory(Path.Combine(projectFolder, "obj"));
        File.WriteAllText(Path.Combine(projectFolder, "obj", "project.assets.json"), assets);
    }
}
