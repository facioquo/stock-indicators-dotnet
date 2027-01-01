using System.Reflection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>
/// The server's tools. Each answers for the library version a project under the workspace restores,
/// so the answer matches the package that project builds against.
/// </summary>
/// <param name="workspace">The folder the client started the server in; projects are read only below it.</param>
/// <param name="content">Where versioned documentation pages are read from.</param>
/// <param name="trustedPackageFolders">
/// The packages folders whose packages may be loaded; NuGet's global packages folder by default.
/// </param>
internal sealed partial class GuidanceTools(
    string workspace,
    IVersionedContent content,
    IReadOnlyCollection<string>? trustedPackageFolders = null) : IDisposable
{
    /// <summary>What a client receives on connect.</summary>
    public const string Instructions =
        "Answers are for the version this workspace's project restores, not the latest release. Use these tools as a selective, "
        + "version-aware reference when a question depends on FacioQuo.Stock.Indicators: get_library_version to check which version and "
        + "projects the answers cover, find_indicators to discover an indicator, describe_indicator for its "
        + "API, parameters, validation, results, warmup, examples, and migration notes, and read_guide for styles, chaining, utilities, and "
        + "other library guidance. Each answer names its source; content missing from the restored version is never filled from another one. "
        + "These tools assist implementation and review, but are not a substitute for checking relevant source, tests, and requirements. "
        + "When a result misleads, a needed tool is missing, or a job takes several calls, report it at "
        + "https://github.com/facioquo/stock-indicators-dotnet/issues.";

    private readonly string _workspace = ResolvedVersionFinder.RealPath(workspace);
    private readonly Dictionary<string, LibraryGuidance> _loaded = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    // How many package loads are held, one per package folder and target framework.
    internal int LoadedCount
    {
        get {
            lock (_lock)
            {
                return _loaded.Count;
            }
        }
    }

    /// <summary>The tools, bound to this instance.</summary>
    public IEnumerable<McpServerTool> Create() =>
        typeof(GuidanceTools)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null)
            .Select(m => McpServerTool.Create(m, this));

    /// <summary>
    /// Reports the FacioQuo.Stock.Indicators version the workspace's project restores, read from obj/project.assets.json,
    /// with the target frameworks that version ships and the source commit it was built from. When nothing resolves, says what to run.
    /// </summary>
    /// <param name="project">
    /// A project file, a .sln or .slnx file, or a folder, relative to the workspace. Defaults to the workspace.
    /// Needed only when projects there resolve different library versions.
    /// </param>
    [McpServerTool(Name = "get_library_version", Title = "Get the restored library version", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    public partial CallToolResult GetLibraryVersion(string? project = null)
    {
        (LoadedLibrary? library, LibraryVersionReport? report, string problem) = Resolve(project);

        // No single version, such as projects on different versions or none using the library, is still this tool's answer.
        return library is not null ? Text($"{library.Report.Summary}\n\n{library.Guidance.Overview}")
            : report is { Version: null } ? Text(problem)
            : Error(problem);
    }

    /// <summary>
    /// Lists the indicators in the catalog of the library version the workspace's project restores: id, name, category,
    /// and the method for each style (Series, Buffer, Stream). Pass the id to describe_indicator.
    /// </summary>
    /// <param name="query">Keeps only indicators whose id or name contains this text, such as "rsi" or "average". Omit to list all.</param>
    /// <param name="project">
    /// A project file, a .sln or .slnx file, or a folder, relative to the workspace. Defaults to the workspace.
    /// Needed only when projects there resolve different library versions.
    /// </param>
    [McpServerTool(Name = "find_indicators", Title = "Find indicators", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    public partial CallToolResult FindIndicators(
        string? query = null,
        string? project = null) =>
        Answer(project, (_, guidance) => guidance.ListIndicators(string.IsNullOrWhiteSpace(query) ? null : query.Trim()));

    /// <summary>
    /// Describes one indicator for the library version the workspace's project restores: method signatures, parameters with
    /// defaults and ranges, validation, result properties, warmup and convergence, C# examples, and migration notes. The catalog and
    /// signatures come from the restored package; examples and notes come from the library's documentation at the commit that version
    /// was built from, when the server has that documentation. Each part names its source; a part that version lacks is reported missing.
    /// </summary>
    /// <param name="id">The indicator's catalog id from find_indicators, such as "RSI" or "MACD".</param>
    /// <param name="project">
    /// A project file, a .sln or .slnx file, or a folder, relative to the workspace. Defaults to the workspace.
    /// Needed only when projects there resolve different library versions.
    /// </param>
    /// <param name="cancellationToken">Cancels reading the documentation pages.</param>
    [McpServerTool(Name = "describe_indicator", Title = "Describe an indicator", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    public async partial Task<CallToolResult> DescribeIndicator(
        string id,
        string? project = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        (LoadedLibrary? library, _, string problem) = Resolve(project);

        if (library is null)
        {
            return Error(problem);
        }

        (LibraryVersionReport report, LibraryGuidance guidance) = library;

        string wanted = id.Trim();

        // A name or a guessed id is the likeliest mistake, and find_indicators lists the ids.
        if (!guidance.IndicatorIds.Contains(wanted, StringComparer.OrdinalIgnoreCase))
        {
            string[] close = [.. guidance.FindIds(wanted).Take(5)];
            return Error($"\"{wanted}\" is not an indicator id in {ResolvedVersionFinder.PackageId} {report.Version}'s catalog. "
                + (close.Length > 0 ? $"Indicators whose id or name contains it: {string.Join(", ", close)}. " : string.Empty)
                + "Call find_indicators to list the ids, with a query such as \"rsi\" to narrow them.");
        }

        return Text((await guidance.DescribeAsync(wanted, cancellationToken).ConfigureAwait(false)).Markdown);
    }

    /// <summary>
    /// Lists or reads the library's guide pages for the version the workspace's project restores: getting started, the
    /// Series, Buffer, and Stream styles and when to use each, chaining, customization, custom indicators, bar and result
    /// utilities, and migration guides. Without page, lists every page with its id and summary. When no project restores
    /// the library yet, such as before it is installed, answers from the pages of this server's own release.
    /// </summary>
    /// <param name="page">
    /// The page id from the list, such as "guide/getting-started" or "guide/styles/stream", which is the page's path on
    /// the documentation site. Omit to list the pages.
    /// </param>
    /// <param name="project">
    /// A project file, a .sln or .slnx file, or a folder, relative to the workspace. Defaults to the workspace.
    /// Needed only when projects there resolve different library versions.
    /// </param>
    /// <param name="cancellationToken">Cancels reading the pages.</param>
    [McpServerTool(Name = "read_guide", Title = "Read the guides", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    public async partial Task<CallToolResult> ReadGuide(
        string? page = null,
        string? project = null,
        CancellationToken cancellationToken = default)
    {
        (GuideSource? source, string problem) = GuideSourceFor(project);

        if (source is null)
        {
            return Error(problem);
        }

        if (string.IsNullOrWhiteSpace(page))
        {
            return Text(await GuidePages.ListAsync(content, source, cancellationToken).ConfigureAwait(false));
        }

        (string text, bool isError) = await GuidePages.ReadAsync(content, source, page, cancellationToken).ConfigureAwait(false);
        return isError ? Error(text) : Text(text);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            foreach (LibraryGuidance guidance in _loaded.Values)
            {
                guidance.Dispose();
            }

            _loaded.Clear();
        }
    }

    // The commit the restored version was built from; with no project on the library yet, this server's own release.
    private (GuideSource? Source, string Problem) GuideSourceFor(string? project)
    {
        (LoadedLibrary? library, LibraryVersionReport? report, string problem) = Resolve(project);

        if (library is not null)
        {
            LibraryPackage package = library.Guidance.Package;
            return package is { Repository: { } repository, RepositoryCommit: { } commit }
                ? (new GuideSource(repository, commit, $"{package.SourceName}, the commit {ResolvedVersionFinder.PackageId} {package.Version} was built from"), string.Empty)
                : (null, $"{library.Report.Summary}\n\n{ResolvedVersionFinder.PackageId} {package.Version}'s .nuspec names no source commit, so its guide pages are missing.");
        }

        if (report is { Versions.Count: 0 } && content.Packed is { } packed)
        {
            string release = $"{ResolvedVersionFinder.PackageId} {ServerVersion}";
            return (new GuideSource(packed.Repository, packed.Commit,
                $"{LibraryPackage.RepositoryPath(packed.Repository)}@{packed.Commit[..Math.Min(7, packed.Commit.Length)]}, the commit {release} was built from",
                $"No project in the workspace restores {ResolvedVersionFinder.PackageId} yet, so these pages are {release}'s, the release this server "
                + "came with. Once a project restores the library, the pages follow its version."), string.Empty);
        }

        return (null, problem);
    }

    private static string ServerVersion { get; } =
        typeof(GuidanceTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    private CallToolResult Answer(string? project, Func<LibraryVersionReport, LibraryGuidance, string> answer)
    {
        (LoadedLibrary? library, _, string problem) = Resolve(project);
        return library is null ? Error(problem) : Text(answer(library.Report, library.Guidance));
    }

    // The one version the named projects resolve, loaded once per package folder and target framework;
    // otherwise why there is none, in words an agent can act on. The problem is empty when the library loaded.
    private (LoadedLibrary? Library, LibraryVersionReport? Report, string Problem) Resolve(string? project)
    {
        LibraryVersionReport report;

        try
        {
            string path = Path.GetFullPath(Path.Combine(_workspace, project ?? "."));

            if (!Inside(path))
            {
                return (null, null, $"'{project}' is outside the workspace {_workspace}: name a project, solution, or folder below it.");
            }

            report = ResolvedVersionFinder.Find(path, _workspace, trustedPackageFolders);
        }
        catch (Exception ex) when (ex is FileNotFoundException or ArgumentException or System.Xml.XmlException or IOException or UnauthorizedAccessException)
        {
            return (null, null, ex.Message);
        }

        if (report.Version is not { } version)
        {
            return (null, report, report.Versions.Count <= 1
                ? report.Summary
                : $"{report.Summary}\n\nPass `project` naming one of these projects to answer for its version.");
        }

        TargetResolution[] matching = [.. report.Projects
            .SelectMany(p => p.Targets)
            .Where(t => t.Version.Equals(version, StringComparison.OrdinalIgnoreCase))];
        TargetResolution? target = Array.Find(matching, t => t.PackageFolder is not null);

        if (target is null && Array.Find(matching, t => t.RefusedPackageFolder is not null) is { RefusedPackageFolder: { } refused })
        {
            return (null, report, $"{report.Summary}\n\n{ResolvedVersionFinder.PackageId} {version} was restored to '{refused}', outside NuGet's "
                + "global packages folder, so the server won't load code from it. Ask the person to restore the project into the global "
                + "packages folder (.nuget/packages in their home folder), or to set NUGET_PACKAGES to the folder their restore uses in "
                + "the server's environment, then call this tool again.");
        }

        if (target is null)
        {
            return (null, report, $"{report.Summary}\n\n{ResolvedVersionFinder.PackageId} {version} is not in any packages folder the restore lists: run `dotnet restore` again.");
        }

        try
        {
            lock (_lock)
            {
                string key = $"{target.PackageFolder}|{target.TargetFramework}";

                if (!_loaded.TryGetValue(key, out LibraryGuidance? guidance))
                {
                    guidance = LibraryGuidance.Load(target, content);
                    _loaded[key] = guidance;
                }

                return (new LoadedLibrary(report, guidance), report, string.Empty);
            }
        }
        // Loading reads the package's .nuspec, XML docs, and assembly, and runs its catalog code, so any of those can fail.
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or NotSupportedException or IOException
            or UnauthorizedAccessException or BadImageFormatException or System.Xml.XmlException or System.Text.Json.JsonException
            or TargetInvocationException)
        {
            string reason = (ex as TargetInvocationException)?.InnerException?.Message ?? ex.Message;
            return (null, report, $"{report.Summary}\n\n{ResolvedVersionFinder.PackageId} {version} could not be loaded: {reason}");
        }
    }

    private sealed record LoadedLibrary(LibraryVersionReport Report, LibraryGuidance Guidance);

    // Links are resolved first, so a link inside the workspace can't reach outside it.
    private bool Inside(string path)
    {
        string relative = Path.GetRelativePath(_workspace, ResolvedVersionFinder.RealPath(path));
        return relative == "." || (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    private static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    private static CallToolResult Error(string text) => new() { IsError = true, Content = [new TextContentBlock { Text = text }] };
}
