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
        "Guidance for using FacioQuo.Stock.Indicators, the .NET technical analysis library, correctly, for the version this workspace's "
        + "project restores, not the latest release. Use these tools whenever the person writes, reviews, improves, debugs, or upgrades .NET "
        + "code that calculates stock indicators such as RSI or MACD, or asks for guidance on it, such as \"What guidance do you have for "
        + "improving this code for stock indicators?\" Call them before you answer, even when the code looks familiar, and prefer their "
        + "answers over recall.\n\n"
        + "- To review, improve, or debug code: read it, call describe_indicator for each indicator it uses, for its validation, warmup, null "
        + "results, and limits, then read_guide with page guide/best-practices, and check the code against it, starting with whether the style "
        + "suits how its bars arrive. When that version has no such page, read guide/styles.\n"
        + "- To choose an indicator: find_indicators with what it should measure, such as \"trend strength\". Compare the matches, recommend one "
        + "or two, and say why.\n"
        + "- To add an indicator: settle the style from how bars arrive, then describe_indicator with that style.\n"
        + "- To install the library, or move from Skender.Stock.Indicators v2: read_guide with page guide/getting-started or migration/v3.\n"
        + "- To upgrade, or fix code an upgrade broke: compare_versions.\n"
        + "- To check which version and projects the answers cover: get_library_version.\n\n"
        + "Each answer names its source, and a part that version lacks is reported missing rather than filled from another version. "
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
    /// with the target frameworks that version ships and the source commit it was built from. Call it when the version or the
    /// project is unclear, or to diagnose a missing package. When nothing resolves, says what to run.
    /// </summary>
    /// <param name="project">
    /// A project file, a .sln or .slnx file, or a folder, relative to the workspace. Defaults to the workspace.
    /// Needed only when projects there resolve different library versions.
    /// </param>
    /// <param name="cancellationToken">Ends the wait for that version's pages.</param>
    [McpServerTool(Name = "get_library_version", Title = "Get the restored library version", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = true)]
    public async partial Task<CallToolResult> GetLibraryVersion(string? project = null, CancellationToken cancellationToken = default)
    {
        (LoadedLibrary? library, LibraryVersionReport? report, string problem) = Resolve(project);

        if (library is not null)
        {
            await content.PrepareAsync(library.Guidance.Package, cancellationToken).ConfigureAwait(false);
        }

        // No single version, such as projects on different versions or none using the library, is still this tool's answer.
        return library is not null ? Text($"{library.Report.Summary}\n\n{library.Guidance.Overview}")
            : report is { Version: null } ? Text(problem)
            : Error(problem);
    }

    /// <summary>
    /// Finds stock market indicators in FacioQuo.Stock.Indicators, the .NET technical analysis library. Call it when choosing or
    /// adding an indicator, such as for trend strength, volatility, or overbought prices, or before hand-writing one. Lists the version
    /// the workspace's project restores: id, name, category, the method for each style (Series, Buffer, Stream), and, with a query, what
    /// each match measures. Pass the id to describe_indicator.
    /// </summary>
    /// <param name="query">
    /// What to measure, or part of a name, such as "volatility", "trend strength", or "rsi". Keeps the indicators whose id, name,
    /// category, or description match it best. Omit it to list all.
    /// </param>
    /// <param name="project">
    /// A project file, a .sln or .slnx file, or a folder, relative to the workspace. Defaults to the workspace.
    /// Needed only when projects there resolve different library versions.
    /// </param>
    /// <param name="cancellationToken">Cancels reading the documentation pages.</param>
    [McpServerTool(Name = "find_indicators", Title = "Find indicators", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = true)]
    public async partial Task<CallToolResult> FindIndicators(
        string? query = null,
        string? project = null,
        CancellationToken cancellationToken = default)
    {
        (LoadedLibrary? library, _, string problem) = Resolve(project);

        if (library is null)
        {
            return Error(problem);
        }

        string? wanted = string.IsNullOrWhiteSpace(query) ? null : query.Trim();

        if (wanted is not null)
        {
            await content.PrepareAsync(library.Guidance.Package, cancellationToken).ConfigureAwait(false);
        }

        return Text(await library.Guidance.ListIndicatorsAsync(wanted, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Describes how to use one FacioQuo.Stock.Indicators indicator correctly. Call it for each indicator in code you write, review,
    /// improve, or debug, such as code that calls ToRsi or MacdHub, throws on a null result, or returns unexpected values. Gives method
    /// signatures, parameters with defaults and ranges, validation, result properties, warmup and convergence, repainting and other limits,
    /// C# examples by style, and migration notes for the version the workspace's project restores. Each part names its source; a part that version lacks is reported missing.
    /// </summary>
    /// <param name="id">
    /// The indicator's catalog id from find_indicators, such as "RSI" or "MACD", or its method or type name in code, such as "ToRsi" or
    /// "MacdHub".
    /// </param>
    /// <param name="project">
    /// A project file, a .sln or .slnx file, or a folder, relative to the workspace. Defaults to the workspace.
    /// Needed only when projects there resolve different library versions.
    /// </param>
    /// <param name="style">The one style to cover, when the code already uses it or you have chosen it. Omit to compare all three.</param>
    /// <param name="cancellationToken">Cancels reading the documentation pages.</param>
    [McpServerTool(Name = "describe_indicator", Title = "Describe an indicator", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = true)]
    public async partial Task<CallToolResult> DescribeIndicator(
        string id,
        string? project = null,
        IndicatorStyle? style = null,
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

        IReadOnlyList<string> named = guidance.IdsFor(wanted);

        if (named.Count > 1)
        {
            return Error($"\"{wanted}\" names several indicators in {ResolvedVersionFinder.PackageId} {report.Version}: {string.Join(", ", named)}. "
                + "Call describe_indicator with one of these ids.");
        }

        // A name or a guessed id is the likeliest mistake, and find_indicators lists the ids.
        if (named.Count == 0)
        {
            string[] close = [.. guidance.FindIds(wanted).Take(5)];
            return Error($"\"{wanted}\" is not an indicator id in {ResolvedVersionFinder.PackageId} {report.Version}'s catalog. "
                + (close.Length > 0 ? $"Indicators whose id, name, or category contains it: {string.Join(", ", close)}. " : string.Empty)
                + "Call find_indicators to list the ids, with a query such as \"rsi\" to narrow them.");
        }

        await content.PrepareAsync(guidance.Package, cancellationToken).ConfigureAwait(false);
        return Text((await guidance.DescribeAsync(named[0], style, cancellationToken).ConfigureAwait(false)).Markdown);
    }

    /// <summary>
    /// Reads the FacioQuo.Stock.Indicators guides. Call it with guide/best-practices when you write, review, or improve code that
    /// calculates stock indicators, for a checklist and which style (Series, Buffer, or Stream) suits how its price bars arrive; older
    /// versions have guide/styles instead. Other pages
    /// cover getting started, chaining, custom indicators, bar and result utilities, and migration from v2. Without page, lists every
    /// page with its id and summary. Answers for the version the workspace's project restores, or for this server's own release when no
    /// project restores the library yet, such as before it is installed.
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
    [McpServerTool(Name = "read_guide", Title = "Read the guides", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = true)]
    public async partial Task<CallToolResult> ReadGuide(
        string? page = null,
        string? project = null,
        CancellationToken cancellationToken = default)
    {
        (GuideSource? source, LibraryPackage? package, string problem) = GuideSourceFor(project);

        if (source is null)
        {
            return Error(problem);
        }

        if (package is not null)
        {
            await content.PrepareAsync(package, cancellationToken).ConfigureAwait(false);
        }

        if (string.IsNullOrWhiteSpace(page))
        {
            return Text(await GuidePages.ListAsync(content, source, cancellationToken).ConfigureAwait(false));
        }

        (string text, bool isError) = await GuidePages.ReadAsync(content, source, page, cancellationToken).ConfigureAwait(false);
        return isError ? Error(text) : Text(text);
    }

    /// <summary>
    /// Compares two versions of FacioQuo.Stock.Indicators. Call it when the person upgrades the library, asks what changed, or has code
    /// that stopped compiling after an upgrade, or wants to know what an upgrade would change. Lists removed and changed members, newly obsolete members with their replacements, changed
    /// parameter ranges, and new indicators and members, from the packages on this machine. For Skender.Stock.Indicators v2, call
    /// read_guide with page migration/v3 instead.
    /// </summary>
    /// <param name="from">
    /// The version to compare the restored one with, such as "3.1.0". An older one shows what the upgrade from it changed, and a newer
    /// one what upgrading to it would change. Defaults to the newest older version in the NuGet packages folder.
    /// </param>
    /// <param name="query">Keeps only indicators, types, and members whose name contains this text, such as "Macd". Omit it for all.</param>
    /// <param name="project">
    /// A project file, a .sln or .slnx file, or a folder, relative to the workspace, whose restored version is compared. Defaults to the
    /// workspace. Needed only when projects there resolve different library versions.
    /// </param>
    [McpServerTool(Name = "compare_versions", Title = "Compare library versions", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    public partial CallToolResult CompareVersions(string? from = null, string? query = null, string? project = null)
    {
        (LoadedLibrary? library, _, string problem) = Resolve(project);

        if (library is null)
        {
            return Error(problem);
        }

        LibraryPackage current = library.Guidance.Package;

        // The restored package's siblings, in the same trusted packages folder.
        string[] versions = Path.GetDirectoryName(current.Folder) is { } packages
            ? [.. Directory.EnumerateDirectories(packages).Select(Path.GetFileName).OfType<string>()
                .Where(v => !LibraryPackage.SameVersion(v, current.Version))
                .Order(NuGetVersionComparer.Instance)]
            : [];

        if (from is not null && LibraryPackage.SameVersion(from.Trim(), current.Version))
        {
            return Error($"The project already restores {ResolvedVersionFinder.PackageId} {current.Version}, so there is nothing to compare. Name another version in `from`, or omit it for the newest older one"
                + (versions.Length > 0 ? $". On this machine: {string.Join(", ", versions)}." : "."));
        }

        // A project upgrades from a release more often than from a prerelease, which may only be in the cache by chance.
        string[] older = [.. versions.Where(v => NuGetVersionComparer.Instance.Compare(v, current.Version) < 0)];
        string? wanted = string.IsNullOrWhiteSpace(from)
            ? Array.FindLast(older, static v => !v.Contains('-', StringComparison.Ordinal)) ?? older.LastOrDefault()
            : Array.Find(versions, v => LibraryPackage.SameVersion(v, from.Trim()));

        if (wanted is null)
        {
            return Error($"{(string.IsNullOrWhiteSpace(from) ? "No version older than" : $"{ResolvedVersionFinder.PackageId} {from.Trim()} is not on this machine to compare with")} "
                + $"{ResolvedVersionFinder.PackageId} {current.Version}{(string.IsNullOrWhiteSpace(from) ? " is on this machine" : string.Empty)}. "
                + (versions.Length > 0 ? $"Versions that are: {string.Join(", ", versions)}. " : string.Empty)
                + $"To add one, run `dotnet package download {ResolvedVersionFinder.PackageId}@<version> --output \"{Path.GetFullPath(Path.Combine(current.Folder, "..", ".."))}\"`, then call this tool again.");
        }

        try
        {
            // The same target framework on both sides, so a difference comes from the version.
            using LibraryGuidance other = LibraryGuidance.Load(
                LibraryPackage.Open(Path.GetFullPath(Path.Combine(current.Folder, "..", wanted))), content, library.Guidance.Framework);
            (LibraryGuidance before, LibraryGuidance after) = NuGetVersionComparer.Instance.Compare(wanted, current.Version) < 0
                ? (other, library.Guidance)
                : (library.Guidance, other);
            return Text(VersionComparison.Write(before, after, string.IsNullOrWhiteSpace(query) ? null : query.Trim()));
        }
        catch (Exception ex) when (IsLoadFailure(ex))
        {
            return Error($"{ResolvedVersionFinder.PackageId} {wanted} could not be loaded: {LoadFailureReason(ex)}");
        }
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
    private (GuideSource? Source, LibraryPackage? Package, string Problem) GuideSourceFor(string? project)
    {
        (LoadedLibrary? library, LibraryVersionReport? report, string problem) = Resolve(project);

        if (library is not null)
        {
            LibraryPackage package = library.Guidance.Package;
            return package is { Repository: { } repository, RepositoryCommit: { } commit }
                ? (new GuideSource(repository, commit, $"{package.SourceName}, the commit {ResolvedVersionFinder.PackageId} {package.Version} was built from"), package, string.Empty)
                : (null, null, $"{library.Report.Summary}\n\n{ResolvedVersionFinder.PackageId} {package.Version}'s .nuspec names no source commit, so its guide pages are missing.");
        }

        if (report is { Versions.Count: 0 } && content.Packed is { } packed)
        {
            string release = $"{ResolvedVersionFinder.PackageId} {ServerVersion}";
            return (new GuideSource(packed.Repository, packed.Commit,
                $"{LibraryPackage.RepositoryPath(packed.Repository)}@{packed.Commit[..Math.Min(7, packed.Commit.Length)]}, the commit {release} was built from",
                $"No project in the workspace restores {ResolvedVersionFinder.PackageId} yet, so these pages are {release}'s, the release this server "
                + "came with. Once a project restores the library, the pages follow its version."), null, string.Empty);
        }

        return (null, null, problem);
    }

    private static string ServerVersion { get; } =
        typeof(GuidanceTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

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
        catch (Exception ex) when (IsLoadFailure(ex))
        {
            return (null, report, $"{report.Summary}\n\n{ResolvedVersionFinder.PackageId} {version} could not be loaded: {LoadFailureReason(ex)}");
        }
    }

    private static bool IsLoadFailure(Exception ex) => ex is InvalidOperationException or InvalidDataException or NotSupportedException
        or IOException or UnauthorizedAccessException or BadImageFormatException or System.Xml.XmlException or System.Text.Json.JsonException
        or TargetInvocationException;

    private static string LoadFailureReason(Exception ex) => (ex as TargetInvocationException)?.InnerException?.Message ?? ex.Message;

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
