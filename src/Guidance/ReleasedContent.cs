using System.Text.RegularExpressions;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>Downloads the guidance package released with one library version into a packages folder.</summary>
/// <param name="version">The version to download, already checked to be a NuGet version.</param>
/// <param name="packagesFolder">The packages folder to place it in.</param>
/// <param name="cancellationToken">Stops the download.</param>
/// <returns>Whether the package was downloaded.</returns>
internal delegate Task<bool> PagesDownload(string version, string packagesFolder, CancellationToken cancellationToken);

/// <summary>
/// Serves the pages packed with this server, and for any other library version the pages packed in the guidance package
/// released with it. Only that package's pages are read; the server in it never runs.
/// </summary>
/// <param name="own">The pages packed with this server.</param>
/// <param name="packagesFolders">NuGet's global packages folders; a download goes in the first.</param>
/// <param name="download">Downloads a release's package, or <see langword="null"/> to read only packages already there.</param>
/// <param name="patience">How long one call waits for a download, which continues after the wait ends.</param>
/// <param name="log">Where the reason a release's pages could not be read goes.</param>
/// <param name="stop">Stops every download when the server stops.</param>
internal sealed partial class ReleasedContent(
    PackedContent own,
    IReadOnlyList<string> packagesFolders,
    PagesDownload? download,
    TimeSpan patience,
    TextWriter log,
    CancellationToken stop) : IVersionedContent
{
    /// <summary>The NuGet package that carries each release's pages.</summary>
    public const string PackageId = "FacioQuo.Stock.Indicators.Guidance";

    private readonly Dictionary<string, Task<PackedContent?>> _releases = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _versions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();

    /// <inheritdoc/>
    public PackedSource? Packed => own.Packed;

    /// <inheritdoc/>
    public async Task PrepareAsync(LibraryPackage package, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);

        if (package is not { Repository: { } repository, RepositoryCommit: { } commit } || own.Covers(repository, commit))
        {
            return;
        }

        // Build metadata, as in 3.2.0+abc, is not part of a NuGet package's identity.
        string version = package.Version.Split('+', 2)[0];
        Task<PackedContent?>? release;

        lock (_lock)
        {
            _versions[commit] = version;

            if (!_releases.TryGetValue(version, out release))
            {
                _releases[version] = release = LoadAsync(version);
            }
        }

        try
        {
            await release.WaitAsync(patience, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The answer says the pages are still downloading, and the next call finds them.
        }
    }

    /// <inheritdoc/>
    public string Origin(Uri repository, string commit)
    {
        if (own.Covers(repository, commit))
        {
            return own.Origin(repository, commit);
        }

        (string? version, Task<PackedContent?>? release) = ReleaseFor(commit);

        return version is null || release is null ? $"not at hand, because no {PackageId} package was looked up for them"
            : !release.IsCompleted ? $"still downloading with {PackageId} {version}; call the tool again in a moment to read them"
            : Found(release) is { } pages
                ? pages.Covers(repository, commit)
                    ? $"packed with {PackageId} {version}"
                    : $"missing, because {PackageId} {version} carries another commit's pages"
            : download is null
                ? $"missing, because this server was told not to download {PackageId} {version}, which carries them"
                : $"missing, because {PackageId} {version}, which would carry them, could not be downloaded or read; versions before 3.1.1 have none, the download needs the .NET SDK 10.0.200 or later, and the server's log has the reason. Restarting the server retries";
    }

    /// <inheritdoc/>
    public Task<VersionedFile> GetAsync(Uri repository, string commit, string path, CancellationToken cancellationToken) =>
        PagesFor(repository, commit)?.GetAsync(repository, commit, path, cancellationToken) ?? Task.FromResult(VersionedFile.Unreadable);

    /// <inheritdoc/>
    public IReadOnlyList<string>? ListPages(Uri repository, string commit, string directory) =>
        PagesFor(repository, commit)?.ListPages(repository, commit, directory);

    /// <summary>Completes when no download is running. Stop them first.</summary>
    internal Task FinishAsync()
    {
        lock (_lock)
        {
            return Task.WhenAll(_releases.Values);
        }
    }

    private PackedContent? PagesFor(Uri repository, string commit) =>
        own.Covers(repository, commit) ? own
            : ReleaseFor(commit).Release is { } release && Found(release) is { } pages && pages.Covers(repository, commit) ? pages
            : null;

    private (string? Version, Task<PackedContent?>? Release) ReleaseFor(string commit)
    {
        lock (_lock)
        {
            return _versions.TryGetValue(commit, out string? version) ? (version, _releases.GetValueOrDefault(version)) : (null, null);
        }
    }

    private static PackedContent? Found(Task<PackedContent?> release) => release.IsCompletedSuccessfully ? release.Result : null;

    private async Task<PackedContent?> LoadAsync(string version)
    {
        // The version becomes a folder name and a command argument, so nothing but a NuGet version may pass.
        if (!NuGetVersion().IsMatch(version))
        {
            return null;
        }

        if (packagesFolders.Select(folder => Read(folder, version)).FirstOrDefault(static pages => pages is not null) is { } restored)
        {
            return restored;
        }

        try
        {
            return download is not null && packagesFolders.Count > 0
                && await download(version, packagesFolders[0], stop).ConfigureAwait(false)
                    ? Read(packagesFolders[0], version)
                    : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Everything but the pages can still be answered.
            await log.WriteLineAsync($"{PackageId} {version} could not be downloaded: {ex.Message}").ConfigureAwait(false);
            return null;
        }
    }

    // tools/{framework}/any/docs/source.json sits beside that release's server, whatever framework it targets.
    private PackedContent? Read(string packagesFolder, string version)
    {
        try
        {
            string tools = ResolvedVersionFinder.Child(ResolvedVersionFinder.Child(ResolvedVersionFinder.Child(packagesFolder, PackageId), version), "tools");
            return !Directory.Exists(tools) ? null
                : Directory.EnumerateDirectories(tools)
                    .Select(static framework => PackedContent.Find(Path.Combine(framework, "any")))
                    .FirstOrDefault(static pages => pages is not null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log.WriteLine($"The pages in {PackageId} {version} in {packagesFolder} could not be read: {ex.Message}");
            return null;
        }
    }

    [GeneratedRegex(@"^\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex NuGetVersion();
}
