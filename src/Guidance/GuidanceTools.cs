using System.ComponentModel;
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
/// <param name="shippedIn">
/// The library version whose package this server shipped in, or <see langword="null"/> for a server built
/// from source. A shipped server answers only for projects that resolve that version.
/// </param>
/// <param name="trustedPackageFolders">
/// The packages folders whose packages may be loaded; NuGet's global packages folder by default.
/// </param>
internal sealed class GuidanceTools(
    string workspace,
    IVersionedContent content,
    string? shippedIn = null,
    IReadOnlyCollection<string>? trustedPackageFolders = null) : IDisposable
{
    /// <summary>What a client receives on connect.</summary>
    public const string Instructions =
        "Answers questions about the FacioQuo.Stock.Indicators .NET library for the version this workspace's project restores, "
        + "not the latest release: call get_library_version first, find_indicators to pick an indicator, then describe_indicator for its "
        + "signatures, parameters, validation, results, warmup, examples, and migration notes. Each part names its source, and a part that "
        + "version lacks is reported missing rather than filled from another version. Prefer these answers over recall when writing code "
        + "against the library. When a result misleads, a needed tool is missing, or a job takes several calls, report it at "
        + "https://github.com/facioquo/stock-indicators-dotnet/issues.";

    private const string ProjectDescription =
        "A project file, a .sln or .slnx file, or a folder, relative to the workspace. Defaults to the workspace. "
        + "Needed only when projects there resolve different library versions.";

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

    /// <summary>The <c>get_library_version</c> tool.</summary>
    /// <param name="project">The project to read; see <see cref="ProjectDescription"/>.</param>
    [McpServerTool(Name = "get_library_version", Title = "Get the restored library version", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Reports the FacioQuo.Stock.Indicators version the workspace's project restores, read from obj/project.assets.json, "
        + "with the target frameworks that version ships and the source commit it was built from. When nothing resolves, says what to run.")]
    public CallToolResult GetLibraryVersion([Description(ProjectDescription)] string? project = null)
    {
        (LibraryVersionReport? report, LibraryGuidance? guidance, string? problem) = Resolve(project);

        // No single version, such as projects on different versions or none using the library, is still this tool's answer.
        return guidance is not null ? Text($"{report!.Summary}\n\n{guidance.Overview}")
            : report is { Version: null } ? Text(problem!)
            : Error(problem!);
    }

    /// <summary>The <c>find_indicators</c> tool.</summary>
    /// <param name="query">Keeps ids or names that contain it.</param>
    /// <param name="project">The project to read; see <see cref="ProjectDescription"/>.</param>
    [McpServerTool(Name = "find_indicators", Title = "Find indicators", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Lists the indicators in the catalog of the library version the workspace's project restores: id, name, category, "
        + "and the method for each style (Series, Buffer, Stream). Pass the id to describe_indicator.")]
    public CallToolResult FindIndicators(
        [Description("Keeps only indicators whose id or name contains this text, such as \"rsi\" or \"average\". Omit to list all.")] string? query = null,
        [Description(ProjectDescription)] string? project = null) =>
        Answer(project, (_, guidance) => guidance.ListIndicators(string.IsNullOrWhiteSpace(query) ? null : query.Trim()));

    /// <summary>The <c>describe_indicator</c> tool.</summary>
    /// <param name="id">The catalog id.</param>
    /// <param name="project">The project to read; see <see cref="ProjectDescription"/>.</param>
    /// <param name="cancellationToken">Cancels reading the documentation pages.</param>
    [McpServerTool(Name = "describe_indicator", Title = "Describe an indicator", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Describes one indicator for the library version the workspace's project restores: method signatures, parameters with "
        + "defaults and ranges, validation, result properties, warmup and convergence, C# examples, and migration notes. The catalog and "
        + "signatures come from the restored package; examples and notes come from the library's documentation at the commit that version "
        + "was built from, when the server has that documentation. Each part names "
        + "its source; a part that version lacks is reported missing.")]
    public async Task<CallToolResult> DescribeIndicator(
        [Description("The indicator's catalog id from find_indicators, such as \"RSI\" or \"MACD\".")] string id,
        [Description(ProjectDescription)] string? project = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        (LibraryVersionReport? report, LibraryGuidance? guidance, string? problem) = Resolve(project);

        if (guidance is null)
        {
            return Error(problem!);
        }

        string wanted = id.Trim();

        // A name or a guessed id is the likeliest mistake, and find_indicators lists the ids.
        if (!guidance.IndicatorIds.Contains(wanted, StringComparer.OrdinalIgnoreCase))
        {
            string[] close = [.. guidance.FindIds(wanted).Take(5)];
            return Error($"\"{wanted}\" is not an indicator id in {ResolvedVersionFinder.PackageId} {report!.Version}'s catalog. "
                + (close.Length > 0 ? $"Indicators whose id or name contains it: {string.Join(", ", close)}. " : string.Empty)
                + "Call find_indicators to list the ids, with a query such as \"rsi\" to narrow them.");
        }

        return Text((await guidance.DescribeAsync(wanted, cancellationToken).ConfigureAwait(false)).Markdown);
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

    private CallToolResult Answer(string? project, Func<LibraryVersionReport, LibraryGuidance, string> answer)
    {
        (LibraryVersionReport? report, LibraryGuidance? guidance, string? problem) = Resolve(project);
        return guidance is null ? Error(problem!) : Text(answer(report!, guidance));
    }

    // The one version the named projects resolve, loaded once per package folder and target framework;
    // otherwise why there is none, in words an agent can act on.
    private (LibraryVersionReport? Report, LibraryGuidance? Guidance, string? Problem) Resolve(string? project)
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
            return (report, null, report.Versions.Count <= 1
                ? report.Summary
                : shippedIn is null
                    ? $"{report.Summary}\n\nPass `project` naming one of these projects to answer for its version."
                    : $"{report.Summary}\n\nThis server shipped in {ResolvedVersionFinder.PackageId} {shippedIn}, so it answers only for a project "
                        + $"that resolves {shippedIn}: pass `project` naming one, if any does. For a project on another version, ask the person to "
                        + $"start the server that project's build stages instead.{StagedServers(report, shippedIn)}");
        }

        // A shipped server holds that version's code, so answering for another would describe the wrong package.
        if (shippedIn is not null && !LibraryPackage.SameVersion(shippedIn, version))
        {
            return (report, null, $"{report.Summary}\n\nThis server shipped in {ResolvedVersionFinder.PackageId} {shippedIn}, not {version}, "
                + "so it can't answer for this project. If the project staged this server and has moved to another version since, ask the "
                + "person to stop the server, run `dotnet build` on the project, then start the server again. Otherwise ask them to start "
                + $"the server the project's build stages instead.{StagedServers(report, shippedIn)}");
        }

        TargetResolution[] matching = [.. report.Projects
            .SelectMany(p => p.Targets)
            .Where(t => t.Version.Equals(version, StringComparison.OrdinalIgnoreCase))];
        TargetResolution? target = Array.Find(matching, t => t.PackageFolder is not null);

        if (target is null && Array.Find(matching, t => t.RefusedPackageFolder is not null) is { RefusedPackageFolder: { } refused })
        {
            return (report, null, $"{report.Summary}\n\n{ResolvedVersionFinder.PackageId} {version} was restored to '{refused}', outside NuGet's "
                + "global packages folder, so the server won't load code from it. Ask the person to restore the project into the global "
                + "packages folder (.nuget/packages in their home folder), or to set NUGET_PACKAGES to the folder their restore uses in "
                + "the server's environment, then call this tool again.");
        }

        if (target is null)
        {
            return (report, null, $"{report.Summary}\n\n{ResolvedVersionFinder.PackageId} {version} is not in any packages folder the restore lists: run `dotnet restore` again.");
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

                return (report, guidance, null);
            }
        }
        // Loading reads the package's .nuspec, XML docs, and assembly, and runs its catalog code, so any of those can fail.
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or NotSupportedException or IOException
            or UnauthorizedAccessException or BadImageFormatException or System.Xml.XmlException or System.Text.Json.JsonException
            or TargetInvocationException)
        {
            string reason = (ex as TargetInvocationException)?.InnerException?.Message ?? ex.Message;
            return (report, null, $"{report.Summary}\n\n{ResolvedVersionFinder.PackageId} {version} could not be loaded: {reason}");
        }
    }

    // Where each project on another version than shippedIn stages its own server by default, as a client would start it.
    // The server can't see a project's build properties, so the paths are defaults, not facts about the project.
    private static string StagedServers(LibraryVersionReport report, string shippedIn)
    {
        // Only servers a project staged in its own obj/ are named; a repository-wide stage holds one version.
        ProjectResolution[] others = [.. report.Projects
            .Where(p => p.State == RestoreState.Resolved && !p.Versions.Any(v => LibraryPackage.SameVersion(shippedIn, v)))];
        string[] servers = [.. others
            .Select(p => (p.ProjectPath, Server: Path.Combine(Path.GetDirectoryName(p.ProjectFile)!, "obj", "stock-indicators-guidance", "stock-indicators-guidance.dll")))
            .Where(p => File.Exists(p.Server))
            .Select(p => $"- {p.ProjectPath}: `dotnet exec \"{p.Server}\"`")];

        return servers.Length == 0 ? string.Empty : "\n\nThese projects staged a server of their own:\n" + string.Join('\n', servers);
    }

    // Links are resolved first, so a link inside the workspace can't reach outside it.
    private bool Inside(string path)
    {
        string relative = Path.GetRelativePath(_workspace, ResolvedVersionFinder.RealPath(path));
        return relative == "." || (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    private static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    private static CallToolResult Error(string text) => new() { IsError = true, Content = [new TextContentBlock { Text = text }] };
}
