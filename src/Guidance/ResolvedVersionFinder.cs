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
    /// <exception cref="UnauthorizedAccessException">Access to a solution file is denied.</exception>
    public static LibraryVersionReport Find(string path)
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

        string[] workspace = [root, Directory.GetCurrentDirectory()];

        return new LibraryVersionReport(
            fullPath,
            [.. projects
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .Select(project => Resolve(project, Path.GetRelativePath(root, project), workspace))]);
    }

    private static bool HasExtension(string path, string extension) =>
        Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase);

    private static bool IsProjectFile(string path) =>
        ProjectExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> SlnxProjectPaths(string solution) =>
        XDocument.Load(solution)
            .Descendants("Project")
            .Select(p => (string?)p.Attribute("Path"))
            .OfType<string>();

    private static IEnumerable<string> SlnProjectPaths(string solution) =>
        File.ReadLines(solution)
            .Select(line => SlnProjectLine().Match(line))
            .Where(m => m.Success)
            .Select(m => m.Groups["path"].Value);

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
            .Where(d => !SkippedFolders.Contains(Path.GetFileName(d)) && !Path.GetFileName(d).StartsWith('.'))
            .SelectMany(EnumerateProjects);

        return here.Concat(below);
    }

    private static ProjectResolution Resolve(string projectFile, string displayPath, string[] workspace)
    {
        if (!File.Exists(projectFile))
        {
            return new ProjectResolution(displayPath, projectFile, RestoreState.Missing, []);
        }

        string assetsFile = Path.Combine(Path.GetDirectoryName(projectFile)!, "obj", "project.assets.json");

        if (!File.Exists(assetsFile))
        {
            return new ProjectResolution(displayPath, projectFile, RestoreState.NotRestored, []);
        }

        try
        {
            using FileStream stream = File.OpenRead(assetsFile);
            using JsonDocument assets = JsonDocument.Parse(stream);
            List<TargetResolution> targets = ReadTargets(assets.RootElement, [.. workspace, .. RepositoryRoot(projectFile)]);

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

    private static List<TargetResolution> ReadTargets(JsonElement assets, string[] workspace)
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
            string? folder = FindPackageFolder(assets, version);
            bool trusted = folder is null || IsTrustedPackageFolder(folder, workspace);
            found.Add(new TargetResolution(target.Name, version, range, central, trusted ? folder : null, trusted ? null : folder));
        }

        return found;
    }

    // The library's entry names its folder below a packages folder; otherwise NuGet's layout is <id>/<version>.
    private static string? FindPackageFolder(JsonElement assets, string version)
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

        return folders.EnumerateObject()
            .Select(folder => relative is null
                ? Child(Child(Path.GetFullPath(folder.Name), PackageId), version)
                : Inside(folder.Name, relative))
            .FirstOrDefault(Directory.Exists);
    }

    // The assets file is workspace content: a cloned repository can commit one whose packages folder sits beside it,
    // holding a planted package whose code a tool call would then load. A folder inside the workspace or its repository
    // is refused unless it is NuGet's global packages folder, which the server finds itself rather than from the assets file.
    private static bool IsTrustedPackageFolder(string packageFolder, string[] workspace)
    {
        string folder = Path.GetFullPath(packageFolder);
        return GlobalPackagesFolders().Any(root => IsWithin(folder, root))
            || !workspace.Any(root => IsWithin(folder, root));
    }

    private static IEnumerable<string> GlobalPackagesFolders()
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

    private static IEnumerable<string> RepositoryRoot(string projectFile)
    {
        for (DirectoryInfo? folder = new FileInfo(projectFile).Directory; folder is not null; folder = folder.Parent)
        {
            if (Directory.Exists(Path.Combine(folder.FullName, ".git")) || File.Exists(Path.Combine(folder.FullName, ".git")))
            {
                return [folder.FullName];
            }
        }

        return [];
    }

    private static bool IsWithin(string path, string folder)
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
    private static string Child(string? parent, string name) =>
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
        && frameworks.EnumerateObject().Any(f => DeclaredLibrary(f.Value) is not null);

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
