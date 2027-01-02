using System.Text.Json;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>Whether a repository file was read, is not there, or could not be read.</summary>
internal enum ContentState
{
    /// <summary>The file was read.</summary>
    Found = 0,

    /// <summary>The source says the file is not at that commit.</summary>
    Absent = 1,

    /// <summary>The read failed, or no pages are at hand, so nothing is known about the file.</summary>
    Unreadable = 2,
}

/// <summary>The outcome of reading one repository file at one commit.</summary>
/// <param name="State">Whether the file was read.</param>
/// <param name="Text">The file's text when <paramref name="State"/> is <see cref="ContentState.Found"/>.</param>
internal sealed record VersionedFile(ContentState State, string? Text = null)
{
    internal static readonly VersionedFile Absent = new(ContentState.Absent);

    internal static readonly VersionedFile Unreadable = new(ContentState.Unreadable);
}

/// <summary>Reads a file from the library's source repository at one commit.</summary>
internal interface IVersionedContent
{
    /// <summary>
    /// Where the files of <paramref name="repository"/> at <paramref name="commit"/> come from, as an answer's
    /// source line names it, such as <c>packed with this server</c>.
    /// </summary>
    /// <param name="repository">The repository the files belong to.</param>
    /// <param name="commit">The commit they are read at.</param>
    string Origin(Uri repository, string commit);

    /// <summary>Makes the pages of the commit <paramref name="package"/> was built from ready to read, where this source can.</summary>
    /// <param name="package">The restored library package whose pages are about to be read.</param>
    /// <param name="cancellationToken">Ends the wait for the pages.</param>
    Task PrepareAsync(LibraryPackage package, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Reads the file at <paramref name="path"/> in <paramref name="repository"/> at <paramref name="commit"/>.</summary>
    /// <param name="repository">The repository, such as <c>https://github.com/facioquo/stock-indicators-dotnet</c>.</param>
    /// <param name="commit">The commit to read at.</param>
    /// <param name="path">The file's path from the repository root.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<VersionedFile> GetAsync(Uri repository, string commit, string path, CancellationToken cancellationToken);

    /// <summary>
    /// The paths of the Markdown files below <paramref name="directory"/> in <paramref name="repository"/> at
    /// <paramref name="commit"/>, or <see langword="null"/> when this source can't list them.
    /// </summary>
    /// <param name="repository">The repository the files belong to.</param>
    /// <param name="commit">The commit to list at.</param>
    /// <param name="directory">The directory's path from the repository root, such as <c>docs/guide</c>.</param>
    IReadOnlyList<string>? ListPages(Uri repository, string commit, string directory) => null;

    /// <summary>The repository and commit of the pages packed with this server, or <see langword="null"/> when none are.</summary>
    PackedSource? Packed => null;
}

/// <summary>The repository and commit a server's packed pages were read at.</summary>
/// <param name="Repository">The library's source repository.</param>
/// <param name="Commit">The commit the pages were read at, which the server's own release was built from.</param>
internal sealed record PackedSource(Uri Repository, string Commit);

/// <summary>Stands in for packed pages in a server built from source, which has no pages beside it.</summary>
internal sealed class UnpackedContent : IVersionedContent
{
    /// <inheritdoc/>
    public string Origin(Uri repository, string commit) => "not packed with this server";

    /// <inheritdoc/>
    public Task<VersionedFile> GetAsync(Uri repository, string commit, string path, CancellationToken cancellationToken) =>
        Task.FromResult(VersionedFile.Unreadable);
}

/// <summary>
/// Reads repository files packed beside the server: a <c>docs</c> folder laid out by repository path,
/// whose <c>source.json</c> names the repository and the commit they were taken at. A file missing from
/// the folder is absent at that commit, so the folder must hold every file of the directories it packs.
/// </summary>
internal sealed class PackedContent : IVersionedContent
{
    private readonly string _root;
    private readonly string _repository;
    private readonly string _commit;
    private readonly Uri _url;

    /// <summary>Reads versioned documentation pages packed beside the server.</summary>
    /// <param name="folder">The server's folder, which holds <c>docs/source.json</c> and the packed pages.</param>
    /// <exception cref="FileNotFoundException">The folder has no packed documentation manifest.</exception>
    /// <exception cref="InvalidDataException">The manifest is not JSON, or does not name a repository and a commit.</exception>
    public PackedContent(DirectoryInfo folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        FileInfo manifest = FindManifest(folder)
            ?? throw new FileNotFoundException("The packed documentation manifest was not found.", Path.Combine(folder.FullName, "docs", "source.json"));

        string? repository = null;
        string? commit = null;

        try
        {
            using JsonDocument source = JsonDocument.Parse(File.ReadAllText(manifest.FullName));
            repository = Text(source.RootElement, "repository");
            commit = Text(source.RootElement, "commit");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{manifest.FullName} is not valid JSON.", e);
        }

        if (repository is not { Length: > 0 } || commit is not { Length: > 0 }
            || !Uri.TryCreate(repository, UriKind.Absolute, out Uri? url))
        {
            throw new InvalidDataException($"{manifest.FullName} must name a repository URL and a commit.");
        }

        _root = Path.GetFullPath(folder.FullName);
        _repository = LibraryPackage.RepositoryPath(url);
        _commit = commit;
        _url = url;
    }

    /// <inheritdoc/>
    public PackedSource Packed => new(_url, _commit);

    /// <inheritdoc/>
    public string Origin(Uri repository, string commit) => Covers(repository, commit)
        ? "packed with this server"
        : "not packed with this server, which carries another release's pages";

    /// <summary>The packed files beside a server, or <see langword="null"/> when none are packed.</summary>
    /// <param name="folder">The server's folder, which holds <c>docs/source.json</c> when files are packed.</param>
    /// <exception cref="InvalidDataException"><c>source.json</c> is not JSON, or does not name a repository and a commit.</exception>
    public static PackedContent? Find(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        try
        {
            return new PackedContent(new DirectoryInfo(folder));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    private static FileInfo? FindManifest(DirectoryInfo folder) =>
        folder.GetDirectories("docs").FirstOrDefault()?.GetFiles("source.json").FirstOrDefault();

    /// <summary>Whether these pages are the ones at <paramref name="commit"/> in <paramref name="repository"/>.</summary>
    /// <param name="repository">The repository asked about.</param>
    /// <param name="commit">The commit asked about.</param>
    internal bool Covers(Uri repository, string commit) =>
        LibraryPackage.RepositoryPath(repository).Equals(_repository, StringComparison.OrdinalIgnoreCase)
        && commit.Equals(_commit, StringComparison.OrdinalIgnoreCase);

    private static string? Text(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private string? ResolvePackedPath(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return null;
        }

        string[] parts = path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length < 2 || !parts[0].Equals("docs", StringComparison.Ordinal))
        {
            return null;
        }

        string[] safeParts = new string[parts.Length];

        for (int i = 0; i < parts.Length; i++)
        {
            string? fileName = Path.GetFileName(parts[i]);

            if (fileName is null || fileName is "." or ".." || Path.IsPathRooted(fileName)
                || !parts[i].Equals(fileName, StringComparison.Ordinal))
            {
                return null;
            }

            safeParts[i] = fileName;
        }

        string docs = Path.GetFullPath(Path.Combine(_root, "docs"));
        string file = Path.GetFullPath(Path.Combine([_root, .. safeParts]));
        string relative = Path.GetRelativePath(docs, file);

        return Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            ? null
            : file;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string>? ListPages(Uri repository, string commit, string directory)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(commit);
        ArgumentNullException.ThrowIfNull(directory);

        if (!Covers(repository, commit) || ResolvePackedPath(directory) is not { } folder)
        {
            return null;
        }

        // The folder holds every page of the directories it packs, so a directory it lacks has none at this commit.
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(_root, file).Replace(Path.DirectorySeparatorChar, '/'))
                .Order(StringComparer.Ordinal)]
            : [];
    }

    /// <inheritdoc/>
    public async Task<VersionedFile> GetAsync(Uri repository, string commit, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(commit);
        ArgumentNullException.ThrowIfNull(path);

        // Files packed at another commit say nothing about this one, and are never shown in its place.
        if (!Covers(repository, commit))
        {
            return VersionedFile.Unreadable;
        }

        string? file = ResolvePackedPath(path);

        if (file is null || !File.Exists(file))
        {
            return VersionedFile.Absent;
        }

        try
        {
            return new VersionedFile(ContentState.Found, await File.ReadAllTextAsync(file, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return VersionedFile.Unreadable;
        }
    }
}
