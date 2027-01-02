using ModelContextProtocol.Protocol;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class ReleasedContentTests(TestContext testContext) : IDisposable
{
    private const string Page = "docs/indicators/rsi.md";
    private static readonly Uri Repository = new("https://github.com/facioquo/stock-indicators-dotnet");
    private static readonly LibraryPackage Old = new("unused", "3.0.4", [], Repository, TwoVersions.OldCommit);
    private static readonly LibraryPackage New = new("unused", "3.1.0", [], Repository, TwoVersions.NewCommit);

    private readonly string _folder = Directory.CreateTempSubdirectory("guidance-released-").FullName;

    private readonly StringWriter _log = new();

    private string Packages => Path.Combine(_folder, "packages");

    [TestMethod]
    public async Task Prepare_PackageAlreadyRestored_ServesItsPagesWithoutADownload()
    {
        AddRelease("3.0.4", TwoVersions.OldCommit, "# Old");
        ReleasedContent content = Content(static (_, _, _) => throw new InvalidOperationException("downloaded"));

        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("# Old", (await Read(content, TwoVersions.OldCommit).ConfigureAwait(false)).Text);
        Assert.AreEqual("# Own", (await Read(content, TwoVersions.NewCommit).ConfigureAwait(false)).Text);
        Assert.AreEqual("packed with FacioQuo.Stock.Indicators.Guidance 3.0.4", content.Origin(Repository, TwoVersions.OldCommit));
        Assert.IsNotNull(content.ListPages(Repository, TwoVersions.OldCommit, "docs/indicators"));
    }

    [TestMethod]
    public async Task Prepare_PackageNotRestored_DownloadsItOnce()
    {
        int downloads = 0;
        ReleasedContent content = Content((version, _, _) => {
            downloads++;
            AddRelease(version, TwoVersions.OldCommit, "# Old");
            return Task.FromResult(true);
        });

        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);
        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(1, downloads);
        Assert.AreEqual("# Old", (await Read(content, TwoVersions.OldCommit).ConfigureAwait(false)).Text);
    }

    [TestMethod]
    public async Task Prepare_OwnVersion_NeitherLooksUpNorDownloads()
    {
        ReleasedContent content = Content(static (_, _, _) => throw new InvalidOperationException("downloaded"));

        await content.PrepareAsync(New, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("packed with this server", content.Origin(Repository, TwoVersions.NewCommit));
    }

    [TestMethod]
    public async Task Prepare_SlowDownload_AnswersWithoutItThenFindsIt()
    {
        TaskCompletionSource<bool> gate = new();
        ReleasedContent content = Content((_, _, _) => gate.Task, TimeSpan.Zero);

        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);
        string waiting = content.Origin(Repository, TwoVersions.OldCommit);
        ContentState state = (await Read(content, TwoVersions.OldCommit).ConfigureAwait(false)).State;

        AddRelease("3.0.4", TwoVersions.OldCommit, "# Old");
        gate.SetResult(true);

        // The load finishes on another thread once the download does.
        while ((await Read(content, TwoVersions.OldCommit).ConfigureAwait(false)).State != ContentState.Found)
        {
            await Task.Delay(10, testContext.CancellationToken).ConfigureAwait(false);
        }

        Assert.StartsWith("still downloading", waiting, StringComparison.Ordinal);
        Assert.AreEqual(ContentState.Unreadable, state);
    }

    [TestMethod]
    public async Task Prepare_DownloadFails_ReportsThePagesMissing()
    {
        ReleasedContent content = Content(static (_, _, _) => Task.FromResult(false));

        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ContentState.Unreadable, (await Read(content, TwoVersions.OldCommit).ConfigureAwait(false)).State);
        Assert.Contains("could not be downloaded", content.Origin(Repository, TwoVersions.OldCommit), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Tools_PagesOfAnotherVersion_AreFetchedByWhicheverToolAsksFirst()
    {
        using Workspace workspace = new();
        workspace.AddProject("App", "3.0.4");

        foreach (Func<GuidanceTools, Task<CallToolResult>> call in (Func<GuidanceTools, Task<CallToolResult>>[])[
            tools => tools.ReadGuide("guide/sample", cancellationToken: testContext.CancellationToken),
            tools => tools.DescribeIndicator("RSI", cancellationToken: testContext.CancellationToken)])
        {
            using GuidanceTools tools = new(workspace.Root, Content((version, _, _) => {
                AddRelease(version, TwoVersions.OldCommit, "# Old\n\n```csharp\nold.ToRsi();\n```");
                return Task.FromResult(true);
            }));

            CallToolResult result = await call(tools).ConfigureAwait(false);

            Assert.Contains("old.ToRsi();", result.Content.OfType<TextContentBlock>().Single().Text, StringComparison.Ordinal);
            Directory.Delete(Packages, recursive: true);
        }
    }

    [TestMethod]
    public async Task Prepare_DownloadsTurnedOff_SaysSo()
    {
        ReleasedContent content = Content(download: null);

        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains("was told not to download", content.Origin(Repository, TwoVersions.OldCommit), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Prepare_PackageHoldsAnotherCommit_NeverServesItsPages()
    {
        AddRelease("3.0.4", "0000000000000000000000000000000000000000", "# Other");
        ReleasedContent content = Content(download: null);

        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ContentState.Unreadable, (await Read(content, TwoVersions.OldCommit).ConfigureAwait(false)).State);
        Assert.Contains("carries another commit's pages", content.Origin(Repository, TwoVersions.OldCommit), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("3.0.4 --source evil")]
    [DataRow("../../3.0.4")]
    public async Task Prepare_VersionThatIsNotANuGetVersion_IsNeverDownloaded(string version)
    {
        ReleasedContent content = Content(static (_, _, _) => throw new InvalidOperationException("downloaded"));

        await content.PrepareAsync(Old with { Version = version }, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ContentState.Unreadable, (await Read(content, TwoVersions.OldCommit).ConfigureAwait(false)).State);
    }

    [TestMethod]
    [DataRow(new[] { ServerLaunch.NoHandoffArgument }, null, false)]
    [DataRow(new string[0], "1", false)]
    [DataRow(new string[0], null, true)]
    public void AllowsDownloads_UnlessTurnedOff(string[] args, string? noHandoff, bool expected) =>
        Assert.AreEqual(expected, ServerLaunch.AllowsDownloads(args, noHandoff));

    [TestMethod]
    public async Task Download_AlreadyStopped_ReportsFailure()
    {
        StringWriter log = new();
        using CancellationTokenSource stop = new();
        await stop.CancelAsync().ConfigureAwait(false);

        bool downloaded = await new PackageDownloader(log, TimeSpan.FromMinutes(1), Installed(), _folder + "-workspace").DownloadAsync("0.0.0-none", Packages, stop.Token).ConfigureAwait(false);

        Assert.IsFalse(downloaded);
        Assert.Contains("was stopped before it finished", log.ToString(), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task Prepare_DownloadThrows_ReportsThePagesMissing()
    {
        ReleasedContent content = Content(static (_, _, _) => throw new IOException("disk"));

        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);
        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ContentState.Unreadable, (await Read(content, TwoVersions.OldCommit).ConfigureAwait(false)).State);
        Assert.Contains("disk", _log.ToString(), StringComparison.Ordinal);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task Download_StoppedWhileRunning_EndsTheCommand()
    {
        string pid = Path.Combine(_folder, "pid");
        string script = Path.Combine(_folder, "dotnet");
        await File.WriteAllTextAsync(script, $"#!/bin/sh\necho $$ > '{pid}.new'\nmv '{pid}.new' '{pid}'\nexec sleep 60\n", testContext.CancellationToken).ConfigureAwait(false);
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        using CancellationTokenSource stop = new();

        Task<bool> download = new PackageDownloader(_log, TimeSpan.FromMinutes(1), script, _folder + "-workspace").DownloadAsync("3.0.4", Packages, stop.Token);

        while (!File.Exists(pid))
        {
            Assert.IsFalse(download.IsCompleted, _log.ToString());
            await Task.Delay(10, testContext.CancellationToken).ConfigureAwait(false);
        }

        using System.Diagnostics.Process command = System.Diagnostics.Process.GetProcessById(
            int.Parse(await File.ReadAllTextAsync(pid, testContext.CancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture));
        await stop.CancelAsync().ConfigureAwait(false);

        Assert.IsFalse(await download.ConfigureAwait(false));
        await command.WaitForExitAsync(testContext.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), testContext.CancellationToken).ConfigureAwait(false);
    }

    [TestMethod]
    public async Task Download_PackagesFolderInsideTheWorkspace_IsRefused()
    {
        bool downloaded = await new PackageDownloader(_log, TimeSpan.FromMinutes(1), Installed(), _folder)
            .DownloadAsync("3.0.4", Packages, testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsFalse(downloaded);
        Assert.Contains("inside this workspace", _log.ToString(), StringComparison.Ordinal);
        Assert.IsFalse(PackageDownloader.ReadsSettingsOf(Path.Combine(_folder, "app"), Packages));

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.IsFalse(PackageDownloader.ReadsSettingsOf(home, Path.Combine(home, ".nuget", "packages")));
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void ReadsSettingsOf_LinkToAPackagesFolderInsideTheWorkspace_IsTrue()
    {
        string workspace = Path.Combine(_folder, "app");
        string link = Path.Combine(_folder, "link");
        Directory.CreateDirectory(Path.Combine(workspace, "packages"));
        Directory.CreateSymbolicLink(link, Path.Combine(workspace, "packages"));

        Assert.IsTrue(PackageDownloader.ReadsSettingsOf(workspace, link));
    }

    [TestMethod]
    public async Task Finish_DownloadStillRunning_WaitsForItToEnd()
    {
        TaskCompletionSource<bool> download = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ReleasedContent content = Content((_, _, _) => download.Task, TimeSpan.FromMilliseconds(1));
        await content.PrepareAsync(Old, testContext.CancellationToken).ConfigureAwait(false);

        Task finish = content.FinishAsync();

        Assert.IsFalse(finish.IsCompleted);
        download.SetResult(false);
        await finish.WaitAsync(TimeSpan.FromSeconds(5), testContext.CancellationToken).ConfigureAwait(false);
    }

    [TestMethod]
    public void Command_StartsInThePackagesFolder_NotTheWorkspace()
    {
        System.Diagnostics.ProcessStartInfo command = PackageDownloader.Command("/usr/bin/dotnet", "3.0.4", Packages);

        Assert.AreEqual(Packages, command.WorkingDirectory);
        Assert.Contains("FacioQuo.Stock.Indicators.Guidance@3.0.4", command.ArgumentList);
        Assert.Contains(Packages, command.ArgumentList);
    }

    [TestMethod]
    public void DotnetPath_RunsOnlyAFileItFoundByFullPath()
    {
        string file = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        string installed = Path.Combine(_folder, "installed");
        Directory.CreateDirectory(installed);
        File.WriteAllText(Path.Combine(installed, file), string.Empty);
        string expected = Path.Combine(installed, file);
        string path = string.Join(Path.PathSeparator, ".", string.Empty, "relative", Path.Combine(_folder, "missing"), installed);

        Assert.AreEqual(expected, PackageDownloader.DotnetPath("/tools/stock-indicators-guidance", name => name == "PATH" ? path : null));
        Assert.AreEqual(expected, PackageDownloader.DotnetPath(null, name => name == "DOTNET_ROOT" ? installed : null));
        Assert.AreEqual(expected, PackageDownloader.DotnetPath(null, name => name == "DOTNET_HOST_PATH" ? expected : null));
        Assert.AreEqual("/usr/bin/dotnet", PackageDownloader.DotnetPath("/usr/bin/dotnet", static _ => null));
        Assert.IsNull(PackageDownloader.DotnetPath(null, static name => name == "PATH" ? "." : "dotnet"));
    }

    private static string? Installed() => PackageDownloader.DotnetPath(Environment.ProcessPath, Environment.GetEnvironmentVariable);

    public void Dispose()
    {
        _log.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private ReleasedContent Content(PagesDownload? download, TimeSpan? patience = null)
    {
        Write(Path.Combine(_folder, "own"), TwoVersions.NewCommit, "# Own");
        PackedContent? own = PackedContent.Find(Path.Combine(_folder, "own"));
        Assert.IsNotNull(own);
        return new ReleasedContent(own, [Packages], download, patience ?? TimeSpan.FromSeconds(30), _log, testContext.CancellationToken);
    }

    private void AddRelease(string version, string commit, string page) =>
        Write(Path.Combine(Packages, "facioquo.stock.indicators.guidance", version, "tools", "net10.0", "any"), commit, page);

    private static void Write(string folder, string commit, string page)
    {
        Directory.CreateDirectory(Path.Combine(folder, "docs", "indicators"));
        File.WriteAllText(Path.Combine(folder, "docs", "source.json"),
            $$"""{ "repository": "https://github.com/facioquo/stock-indicators-dotnet", "commit": "{{commit}}" }""");
        File.WriteAllText(Path.Combine(folder, Page), page);
        Directory.CreateDirectory(Path.Combine(folder, "docs", "guide"));
        File.WriteAllText(Path.Combine(folder, "docs", "guide", "sample.md"), page);
    }

    private Task<VersionedFile> Read(ReleasedContent content, string commit) =>
        content.GetAsync(Repository, commit, Page, testContext.CancellationToken);
}
