using System.Xml.Linq;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>One restored version of the library package, read from its folder in a NuGet packages folder.</summary>
/// <param name="Folder">The package folder, such as <c>~/.nuget/packages/facioquo.stock.indicators/3.1.0</c>.</param>
/// <param name="Version">The package version its <c>.nuspec</c> declares.</param>
/// <param name="TargetFrameworks">The target frameworks the package ships a library for, oldest first.</param>
/// <param name="Repository">The source repository the <c>.nuspec</c> names, or <see langword="null"/>.</param>
/// <param name="RepositoryCommit">The source commit the package was built from, or <see langword="null"/>.</param>
/// <param name="ReleaseNotes">The release notes the <c>.nuspec</c> carries, or <see langword="null"/>, as in 3.2.0 and earlier.</param>
internal sealed record LibraryPackage(
    string Folder,
    string Version,
    IReadOnlyList<string> TargetFrameworks,
    Uri? Repository,
    string? RepositoryCommit,
    string? ReleaseNotes = null)
{
    internal const string AssemblyName = "FacioQuo.Stock.Indicators";

    /// <summary>Reads the package in <paramref name="folder"/>.</summary>
    /// <param name="folder">The package folder.</param>
    /// <exception cref="FileNotFoundException">The folder holds no library <c>.nuspec</c>.</exception>
    /// <exception cref="InvalidDataException">The <c>.nuspec</c> is not well-formed or has no version.</exception>
    public static LibraryPackage Open(string folder)
    {
        string fullFolder = Path.GetFullPath(folder);
        string nuspec = Directory.Exists(fullFolder)
            ? Directory.EnumerateFiles(fullFolder, "*.nuspec").FirstOrDefault(static f =>
                Path.GetFileNameWithoutExtension(f).Equals(ResolvedVersionFinder.PackageId, StringComparison.OrdinalIgnoreCase)) ?? string.Empty
            : string.Empty;

        if (nuspec.Length == 0)
        {
            throw new FileNotFoundException($"No {ResolvedVersionFinder.PackageId} package is restored at '{fullFolder}'.", fullFolder);
        }

        XElement metadata = ReadNuspec(nuspec).Root?.Elements().FirstOrDefault(static e => e.Name.LocalName == "metadata")
            ?? throw new InvalidDataException($"'{nuspec}' has no metadata element.");
        string version = metadata.Elements().FirstOrDefault(static e => e.Name.LocalName == "version")?.Value.Trim() is { Length: > 0 } v
            ? v
            : throw new InvalidDataException($"'{nuspec}' has no version element.");
        XElement? repository = metadata.Elements().FirstOrDefault(static e => e.Name.LocalName == "repository");

        string libFolder = Path.Combine(fullFolder, "lib");
        List<string> frameworks = Directory.Exists(libFolder)
            ? [.. Directory.EnumerateDirectories(libFolder)
                .Where(static d => File.Exists(Path.Combine(d, $"{AssemblyName}.dll")))
                .Select(Path.GetFileName)
                .OfType<string>()
                .OrderBy(FrameworkVersion)]
            : [];

        return new LibraryPackage(
            fullFolder,
            version,
            frameworks,
            Uri.TryCreate((string?)repository?.Attribute("url"), UriKind.Absolute, out Uri? url) ? url : null,
            (string?)repository?.Attribute("commit"),
            metadata.Elements().FirstOrDefault(static e => e.Name.LocalName == "releaseNotes")?.Value.Trim() is { Length: > 0 } notes ? notes : null);
    }

    private static XDocument ReadNuspec(string nuspec)
    {
        try
        {
            return XDocument.Load(nuspec);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new InvalidDataException($"'{nuspec}' is not well-formed XML: {ex.Message}", ex);
        }
    }

    /// <summary>The short commit, and the repository it belongs to, for naming a source in an answer.</summary>
    internal string SourceName => RepositoryCommit is { } commit
        ? $"{RepositoryName}@{commit[..Math.Min(7, commit.Length)]}"
        : RepositoryName;

    internal string RepositoryName => Repository is { } url
        ? RepositoryPath(url)
        : "the library's repository";

    // "/facioquo/stock-indicators-dotnet.git/" -> "facioquo/stock-indicators-dotnet"
    internal static string RepositoryPath(Uri repository)
    {
        string path = repository.AbsolutePath.Trim('/');
        return path.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? path[..^4] : path;
    }

    // The shipped target framework to load in this process: preferred when the running runtime can load it, otherwise the newest one it can.
    // Only plain netN.M frameworks (.NET 5 or later) count; netstandard, .NET Framework, and OS-specific targets are never loaded.
    internal string? LoadableFramework(string? preferred)
    {
        Version runtime = new(Environment.Version.Major, Environment.Version.Minor);
        List<string> loadable = [.. TargetFrameworks.Where(f => FrameworkVersion(f) is { Major: >= 5 } v && v <= runtime)];

        return preferred is not null && loadable.Contains(preferred, StringComparer.OrdinalIgnoreCase)
            ? preferred
            : loadable.LastOrDefault();
    }

    // The assets file holds NuGet's normalized version and the .nuspec the author's text, so "3.1.0.0" and
    // "3.1.0+abc" both match "3.1.0"; a prerelease label must match.
    internal static bool SameVersion(string nuspec, string resolved) =>
        Normalize(nuspec).Equals(Normalize(resolved), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string version)
    {
        string release = version.Split('+', 2)[0].Trim();
        string[] parts = release.Split('-', 2);

        if (!System.Version.TryParse(parts[0].Contains('.', StringComparison.Ordinal) ? parts[0] : $"{parts[0]}.0", out Version? core))
        {
            return release;
        }

        string numbers = $"{core.Major}.{core.Minor}.{Math.Max(core.Build, 0)}{(core.Revision > 0 ? $".{core.Revision}" : string.Empty)}";
        return parts.Length == 2 ? $"{numbers}-{parts[1]}" : numbers;
    }

    // "net10.0" -> 10.0; anything else, such as "netstandard2.0" or "net8.0-windows", is 0.0 and sorts first.
    internal static Version FrameworkVersion(string framework) =>
        framework.StartsWith("net", StringComparison.OrdinalIgnoreCase)
        && System.Version.TryParse(framework[3..], out Version? version)
            ? version
            : new Version(0, 0);
}
