namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>What the search found for a project: a resolved library version, or why there is none.</summary>
internal enum RestoreState
{
    /// <summary>The restore assets list a resolved library version.</summary>
    Resolved = 0,

    /// <summary>The project is restored, and neither it nor its dependencies use the library.</summary>
    NotReferenced = 1,

    /// <summary>
    /// No readable restore assets list the library, though the project may declare it: it was never
    /// restored, its last restore failed, or its restore output is outside <c>obj/</c>.
    /// </summary>
    NotRestored = 2,

    /// <summary>The solution lists the project, but its file is not on disk.</summary>
    Missing = 3,

    /// <summary>The solution lists the project outside the workspace, so it is not read.</summary>
    OutsideWorkspace = 4,
}

/// <summary>The library version one target framework of a project resolves.</summary>
/// <param name="TargetFramework">The target framework alias, such as <c>net10.0</c>.</param>
/// <param name="Version">The version NuGet resolved.</param>
/// <param name="RequestedRange">
/// The version range the project asks for, such as <c>[3.*, )</c>; <see langword="null"/> when the
/// library arrives only through another project or package.
/// </param>
/// <param name="CentrallyManaged">Whether the requested version comes from <c>Directory.Packages.props</c>.</param>
/// <param name="PackageFolder">
/// The restored package's folder in a NuGet packages folder the assets list, or <see langword="null"/>
/// when it is not on disk or is refused.
/// </param>
/// <param name="RefusedPackageFolder">
/// The restored package's folder when it sits inside the workspace, where the server won't load code from it.
/// </param>
internal sealed record TargetResolution(
    string TargetFramework,
    string Version,
    string? RequestedRange,
    bool CentrallyManaged,
    string? PackageFolder = null,
    string? RefusedPackageFolder = null);

/// <summary>What the search found for one project: its resolved library versions, or why it has none.</summary>
/// <param name="ProjectPath">The project file, relative to the searched folder, for display.</param>
/// <param name="ProjectFile">The project file's full path, for commands run from any folder.</param>
/// <param name="State">Whether the project resolves the library, and if not, why.</param>
/// <param name="Targets">One entry per target framework that resolves the library.</param>
internal sealed record ProjectResolution(
    string ProjectPath,
    string ProjectFile,
    RestoreState State,
    IReadOnlyList<TargetResolution> Targets)
{
    /// <summary>The distinct versions this project resolves across its target frameworks.</summary>
    public IReadOnlyList<string> Versions { get; } = [.. Targets.Select(static t => t.Version).Distinct(StringComparer.OrdinalIgnoreCase)];
}

/// <summary>The library versions the projects under one path resolve.</summary>
/// <param name="SearchPath">The full path that was searched.</param>
/// <param name="Projects">Every project found or listed, in path order, including listed projects missing from disk.</param>
internal sealed record LibraryVersionReport(
    string SearchPath,
    IReadOnlyList<ProjectResolution> Projects)
{
    /// <summary>The distinct versions resolved across every project.</summary>
    public IReadOnlyList<string> Versions { get; } = [.. Projects.SelectMany(static p => p.Versions).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// The one version every resolving project agrees on, or <see langword="null"/> when none
    /// resolves or they disagree.
    /// </summary>
    public string? Version => Versions.Count == 1 ? Versions[0] : null;

    /// <summary>A plain-language answer an agent can relay, including what to run when nothing resolves.</summary>
    public string Summary => LibraryVersionSummary.Write(this);
}
