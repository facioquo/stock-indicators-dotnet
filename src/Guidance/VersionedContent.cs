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

    /// <summary>Reads the file at <paramref name="path"/> in <paramref name="repository"/> at <paramref name="commit"/>.</summary>
    /// <param name="repository">The repository, such as <c>https://github.com/facioquo/stock-indicators-dotnet</c>.</param>
    /// <param name="commit">The commit to read at.</param>
    /// <param name="path">The file's path from the repository root.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<VersionedFile> GetAsync(Uri repository, string commit, string path, CancellationToken cancellationToken);
}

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

    private PackedContent(string root, string repository, string commit)
    {
        _root = root;
        _repository = repository;
        _commit = commit;
    }

    /// <inheritdoc/>
    public string Origin(Uri repository, string commit) => Covers(repository, commit)
        ? "packed with this server"
        : "not packed with this server, which carries another release's pages; restarting the server after a restore or upgrade loads the matching release's, where one exists";

    /// <summary>The packed files beside a server, or <see langword="null"/> when none are packed.</summary>
    /// <param name="folder">The server's folder, which holds <c>docs/source.json</c> when files are packed.</param>
    /// <exception cref="InvalidDataException"><c>source.json</c> is not JSON, or does not name a repository and a commit.</exception>
    public static PackedContent? Find(string folder)
    {
        string manifest = Path.Combine(folder, "docs", "source.json");

        if (!File.Exists(manifest))
        {
            return null;
        }

        string? repository = null;
        string? commit = null;

        try
        {
            using JsonDocument source = JsonDocument.Parse(File.ReadAllText(manifest));
            repository = Text(source.RootElement, "repository");
            commit = Text(source.RootElement, "commit");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{manifest} is not valid JSON.", e);
        }

        return repository is { Length: > 0 } && commit is { Length: > 0 } && Uri.TryCreate(repository, UriKind.Absolute, out Uri? url)
            ? new PackedContent(Path.GetFullPath(folder), LibraryPackage.RepositoryPath(url), commit)
            : throw new InvalidDataException($"{manifest} must name a repository URL and a commit.");
    }

    private bool Covers(Uri repository, string commit) =>
        LibraryPackage.RepositoryPath(repository).Equals(_repository, StringComparison.OrdinalIgnoreCase)
        && commit.Equals(_commit, StringComparison.OrdinalIgnoreCase);

    private static string? Text(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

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

        string docs = Path.Combine(_root, "docs") + Path.DirectorySeparatorChar;
        string file = Path.GetFullPath(Path.Combine(_root, path));

        if (!file.StartsWith(docs, StringComparison.Ordinal) || !File.Exists(file))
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
