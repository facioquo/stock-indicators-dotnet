using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>
/// Reads the library version each project restores from NuGet's <c>obj/project.assets.json</c>,
/// which records the outcome of every range, floating version, and central pin.
/// </summary>
internal static partial class ResolvedVersionFinder
{
    /// <summary>The library's NuGet package id.</summary>
    public const string PackageId = "FacioQuo.Stock.Indicators";

    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj"];

    // Links are skipped so a link back up the tree cannot loop; hidden, system, and unreadable entries are not the caller's question.
    private static readonly EnumerationOptions Walk = new() {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };

    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "node_modules", "artifacts",
    };

    /// <summary>Reports the resolved library version of every project <paramref name="path"/> names.</summary>
    /// <param name="path">
    /// A project file; a <c>.sln</c> or <c>.slnx</c> file, whose listed projects are read; or a folder,
    /// whose projects are found at any depth below it.
    /// </param>
    /// <exception cref="FileNotFoundException">Nothing exists at <paramref name="path"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is a file of another kind.</exception>
    /// <exception cref="System.Xml.XmlException">A <c>.slnx</c> file is not well-formed XML.</exception>
    /// <exception cref="IOException">A solution file cannot be read.</exception>
    /// <param name="workspace">
    /// The folder the reads are confined to, or <see langword="null"/> for none: a project a solution lists outside it,
    /// through a link or a climbing path, is reported but not read.
    /// </param>
    /// <param name="trustedPackageFolders">
    /// The packages folders whose packages may be loaded; NuGet's global packages folder by default.
    /// </param>
    /// <exception cref="UnauthorizedAccessException">Access to a solution file is denied.</exception>
    public static LibraryVersionReport Find(string path, string? workspace = null, IReadOnlyCollection<string>? trustedPackageFolders = null)
    {
        string fullPath = Path.GetFullPath(path);
        string folder = Path.GetDirectoryName(fullPath) ?? fullPath;

        (string root, IEnumerable<string> projects) = fullPath switch {
            _ when Directory.Exists(fullPath) => (fullPath, EnumerateProjects(fullPath)),
            _ when !File.Exists(fullPath) => throw new FileNotFoundException($"Nothing exists at '{fullPath}'.", fullPath),
            _ when IsProjectFile(fullPath) => (folder, [fullPath]),
            _ when HasExtension(fullPath, ".slnx") => (folder, ListedProjects(folder, SlnxProjectPaths(fullPath))),
            _ when HasExtension(fullPath, ".sln") => (folder, ListedProjects(folder, SlnProjectPaths(fullPath))),
            _ => throw new ArgumentException($"'{fullPath}' is not a project file, a solution file, or a folder.", nameof(path)),
        };

        string? boundary = workspace is null ? null : RealPath(workspace);
        string[] trusted = [.. (trustedPackageFolders ?? GlobalPackagesFolders()).Select(RealPath)];

        return new LibraryVersionReport(
            fullPath,
            [.. projects
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .Select(project => boundary is null || IsWithin(RealPath(project), boundary)
                    ? Resolve(project, Path.GetRelativePath(root, project), trusted)
                    : new ProjectResolution(Path.GetRelativePath(root, project), project, RestoreState.OutsideWorkspace, []))]);
    }

    private static bool HasExtension(string path, string extension) =>
        Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase);

    private static bool IsProjectFile(string path) =>
        ProjectExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> SlnxProjectPaths(string solution) =>
        XDocument.Load(solution)
            .Descendants("Project")
            .Select(static p => (string?)p.Attribute("Path"))
            .OfType<string>();

    private static IEnumerable<string> SlnProjectPaths(string solution) =>
        File.ReadLines(solution)
            .Select(static line => SlnProjectLine().Match(line))
            .Where(static m => m.Success)
            .Select(static m => m.Groups["path"].Value);

    // Solution paths use backslashes on every platform. Solution folders share the Project line but have no extension.
    // A listed project missing from disk is kept, so the report names it instead of silently covering less.
    private static IEnumerable<string> ListedProjects(string folder, IEnumerable<string> listed) =>
        listed
            .Select(p => Path.GetFullPath(Path.Combine(folder, p.Replace('\\', Path.DirectorySeparatorChar))))
            .Where(IsProjectFile);

    [GeneratedRegex(@"^Project\(""[^""]*""\)\s*=\s*""[^""]*""\s*,\s*""(?<path>[^""]+)""")]
    private static partial Regex SlnProjectLine();

    private static IEnumerable<string> EnumerateProjects(string folder)
    {
        IEnumerable<string> here = Directory.EnumerateFiles(folder, "*", Walk).Where(IsProjectFile);

        IEnumerable<string> below = Directory.EnumerateDirectories(folder, "*", Walk)
            .Where(static d => !SkippedFolders.Contains(Path.GetFileName(d)) && !Path.GetFileName(d).StartsWith('.'))
            .SelectMany(EnumerateProjects);

        return here.Concat(below);
    }

    private static ProjectResolution Resolve(string projectFile, string displayPath, string[] trusted)
    {
        if (!File.Exists(projectFile))
        {
            return new ProjectResolution(displayPath, projectFile, RestoreState.Missing, []);
        }

        string assetsFolder = Path.GetFullPath(Path.Combine(projectFile, "..", "obj"));
        string assetsFile = Path.Combine(assetsFolder, "project.assets.json");

        if (!File.Exists(assetsFile))
        {
            return new ProjectResolution(displayPath, projectFile, RestoreState.NotRestored, []);
        }

        try
        {
            using FileStream stream = File.OpenRead(assetsFile);
            using JsonDocument assets = JsonDocument.Parse(stream);
            List<TargetResolution> targets = ReadTargets(assets.RootElement, assetsFolder, trusted);

            // Declared but unresolved means the last restore failed or is stale, not that the library is absent.
            RestoreState state = targets.Count > 0 ? RestoreState.Resolved
                : DeclaresLibrary(assets.RootElement) ? RestoreState.NotRestored
                : RestoreState.NotReferenced;

            return new ProjectResolution(displayPath, projectFile, state, targets);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // An assets file that is half-written, oddly shaped, or locked says nothing reliable; a fresh restore rewrites it.
            return new ProjectResolution(displayPath, projectFile, RestoreState.NotRestored, []);
        }
    }

    private static List<TargetResolution> ReadTargets(JsonElement assets, string assetsFolder, string[] trusted)
    {
        List<TargetResolution> found = [];

        if (!assets.TryGetProperty("targets", out JsonElement targets) || targets.ValueKind != JsonValueKind.Object)
        {
            return found;
        }

        foreach (JsonProperty target in targets.EnumerateObject())
        {
            // "net10.0/linux-x64" repeats "net10.0" for a runtime identifier; the version is the same.
            if (target.Name.Contains('/', StringComparison.Ordinal))
            {
                continue;
            }

            string? version = target.Value.EnumerateObject()
                .Select(library => library.Name.Split('/', 2))
                .Where(parts => parts.Length == 2 && parts[0].Equals(PackageId, StringComparison.OrdinalIgnoreCase))
                .Select(parts => parts[1])
                .FirstOrDefault();

            if (version is null)
            {
                continue;
            }

            (string? range, bool central) = ReadRequest(assets, target.Name);
            string? folder = FindPackageFolder(assets, assetsFolder, version);
            bool allowed = folder is null || trusted.Any(root => IsWithin(RealPath(folder), root));
            found.Add(new TargetResolution(target.Name, version, range, central, allowed ? folder : null, allowed ? null : folder));
        }

        return found;
    }

    // The library's entry names its folder below a packages folder; otherwise NuGet's layout is <id>/<version>.
    private static string? FindPackageFolder(JsonElement assets, string assetsFolder, string version)
    {
        if (!assets.TryGetProperty("packageFolders", out JsonElement folders) || folders.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? relative = null;

        if (assets.TryGetProperty("libraries", out JsonElement libraries)
            && libraries.ValueKind == JsonValueKind.Object
            && libraries.EnumerateObject().FirstOrDefault(l => l.Name.Equals($"{PackageId}/{version}", StringComparison.OrdinalIgnoreCase)) is { Value.ValueKind: JsonValueKind.Object } library
            && library.Value.TryGetProperty("path", out JsonElement path)
            && path.GetString() is { Length: > 0 } listed)
        {
            relative = listed;
        }

        // A relative key resolves against the assets file, not the server's working folder.
        return folders.EnumerateObject()
            .Select(folder => Path.GetFullPath(folder.Name, assetsFolder))
            .Select(folder => relative is null ? Child(Child(folder, PackageId), version) : Inside(folder, relative))
            .FirstOrDefault(Directory.Exists);
    }

    // The assets file is workspace content, so it can name any packages folder, including one beside a cloned
    // repository or an extracted archive that holds a planted package whose code a tool call would then load.
    // Only NuGet's global packages folder is trusted, which the server finds itself rather than from the assets file.
    internal static IEnumerable<string> GlobalPackagesFolders()
    {
        if (Environment.GetEnvironmentVariable("NUGET_PACKAGES") is { Length: > 0 } configured)
        {
            yield return configured;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (home.Length > 0)
        {
            yield return Path.Combine(home, ".nuget", "packages");
        }
    }

    // The full path with every link along it resolved, so a link inside a folder can't reach outside it.
    // The part of the path that doesn't exist yet is kept as written.
    internal static string RealPath(string path)
    {
        string full = Path.GetFullPath(path);
        string current = Path.GetPathRoot(full) ?? string.Empty;

        foreach (string part in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);

            if (entry.Exists && entry.LinkTarget is not null && entry.ResolveLinkTarget(returnFinalTarget: true) is { } target)
            {
                current = RealPath(target.FullName);
            }
        }

        return current;
    }

    internal static bool IsWithin(string path, string folder)
    {
        StringComparison comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        return (Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar).StartsWith(root, comparison);
    }

    // A listed path that is rooted or climbs out of its packages folder is ignored, so the assets file can't point the load elsewhere.
    private static string Inside(string packagesFolder, string relative)
    {
        if (Path.IsPathRooted(relative))
        {
            return string.Empty;
        }

        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(packagesFolder)) + Path.DirectorySeparatorChar;
        string candidate = Path.GetFullPath(Path.Combine(root, relative));
        return candidate.StartsWith(root, StringComparison.Ordinal) ? candidate : string.Empty;
    }

    // NuGet lowercases folder names, so a child is matched ignoring case.
    internal static string Child(string? parent, string name) =>
        parent is not null && Directory.Exists(parent)
            ? Directory.EnumerateDirectories(parent).FirstOrDefault(d => Path.GetFileName(d).Equals(name, StringComparison.OrdinalIgnoreCase)) ?? string.Empty
            : string.Empty;

    private static (string? Range, bool CentrallyManaged) ReadRequest(JsonElement assets, string targetAlias)
    {
        if (!TryGetFrameworks(assets, out JsonElement frameworks)
            || !frameworks.TryGetProperty(targetAlias, out JsonElement framework)
            || DeclaredLibrary(framework) is not { } dependency)
        {
            return (null, false);
        }

        string? range = dependency.TryGetProperty("version", out JsonElement v) ? v.GetString() : null;
        bool central = dependency.TryGetProperty("versionCentrallyManaged", out JsonElement c) && c.ValueKind == JsonValueKind.True;
        return (range, central);
    }

    private static bool DeclaresLibrary(JsonElement assets) =>
        TryGetFrameworks(assets, out JsonElement frameworks)
        && frameworks.EnumerateObject().Any(static f => DeclaredLibrary(f.Value) is not null);

    private static bool TryGetFrameworks(JsonElement assets, out JsonElement frameworks)
    {
        frameworks = default;
        return assets.TryGetProperty("project", out JsonElement project)
            && project.TryGetProperty("frameworks", out frameworks)
            && frameworks.ValueKind == JsonValueKind.Object;
    }

    private static JsonElement? DeclaredLibrary(JsonElement framework)
    {
        if (!framework.TryGetProperty("dependencies", out JsonElement dependencies) || dependencies.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (JsonProperty dependency in dependencies.EnumerateObject())
        {
            if (dependency.Name.Equals(PackageId, StringComparison.OrdinalIgnoreCase))
            {
                return dependency.Value;
            }
        }

        return null;
    }
}
