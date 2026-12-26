using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>Where the guide pages an answer quotes are read, and how its source line names them.</summary>
/// <param name="Repository">The library's source repository.</param>
/// <param name="Commit">The commit the pages are read at.</param>
/// <param name="Description">The commit and why it was chosen, as the source line names it.</param>
/// <param name="Note">A line that leads the answer, such as why no restored version was used; may be empty.</param>
internal sealed record GuideSource(Uri Repository, string Commit, string Description, string Note = "");

/// <summary>
/// Lists and reads the library's guide pages: the documentation site's guides, indicator styles, utilities, and
/// migration guides, each read at one commit. Page ids are the site's paths, such as <c>guide/styles/stream</c>.
/// </summary>
internal static partial class GuidePages
{
    /// <summary>The documentation directories whose pages the tool serves.</summary>
    internal static readonly string[] Directories = ["docs/guide", "docs/utilities", "docs/migration"];

    private const string SiteUrl = "https://dotnet.stockindicators.dev/";

    // How deep included pages may include others; the site's includes are one level deep.
    private const int MaxIncludeDepth = 3;

    /// <summary>Every page at the source's commit, one line each with its title and description.</summary>
    /// <param name="content">Where the pages are read from.</param>
    /// <param name="source">The repository and commit to read at.</param>
    /// <param name="cancellationToken">Cancels reading the pages.</param>
    /// <returns>The list, or a note that the pages at that commit are missing.</returns>
    internal static async Task<string> ListAsync(IVersionedContent content, GuideSource source, CancellationToken cancellationToken)
    {
        if (Paths(content, source) is not { } paths)
        {
            return Missing(content, source);
        }

        StringBuilder text = new(Lead(source));

        foreach (string path in paths)
        {
            VersionedFile file = await content.GetAsync(source.Repository, source.Commit, path, cancellationToken).ConfigureAwait(false);
            (string? title, string? description) = file.Text is { } page ? Header(page) : (null, null);
            text.Append(CultureInfo.InvariantCulture, $"- {Id(path)}: {title ?? Id(path)}{(description is null ? string.Empty : $". {description}")}\n");
        }

        return $"{text}\nPass an id to read_guide as page to read it.\n\nSource: {string.Join(", ", Directories)} at {source.Description}, {content.Origin(source.Repository, source.Commit)}";
    }

    /// <summary>One page at the source's commit, with its includes inlined and its front matter dropped.</summary>
    /// <param name="content">Where the pages are read from.</param>
    /// <param name="source">The repository and commit to read at.</param>
    /// <param name="page">The page id, such as <c>guide/getting-started</c>; a site URL or file path also works.</param>
    /// <param name="cancellationToken">Cancels reading the page.</param>
    /// <returns>The page, or why it can't be read and <see langword="true"/> for an error.</returns>
    internal static async Task<(string Text, bool IsError)> ReadAsync(
        IVersionedContent content, GuideSource source, string page, CancellationToken cancellationToken)
    {
        if (Paths(content, source) is not { } paths)
        {
            return (Missing(content, source), false);
        }

        string wanted = Normalize(page);
        string[] matches = [.. paths.Where(p => Id(p).Equals(wanted, StringComparison.OrdinalIgnoreCase))];

        // A bare page name, such as "getting-started", is enough when one page has it.
        if (matches.Length == 0)
        {
            matches = [.. paths.Where(p => Id(p).EndsWith($"/{wanted}", StringComparison.OrdinalIgnoreCase))];
        }

        if (matches.Length != 1)
        {
            string[] close = [.. (matches.Length > 1 ? matches : paths.Where(p => Id(p).Contains(wanted, StringComparison.OrdinalIgnoreCase))).Select(Id)];
            return ($"\"{page.Trim()}\" is not {(matches.Length > 1 ? "one" : "a")} guide page id at {source.Description}. "
                + (close.Length > 0 ? $"Page ids that match it: {string.Join(", ", close)}. " : string.Empty)
                + "Call read_guide without page to list the ids.", true);
        }

        string path = matches[0];
        VersionedFile file = await content.GetAsync(source.Repository, source.Commit, path, cancellationToken).ConfigureAwait(false);

        if (file.Text is not { } text)
        {
            return ($"{path} could not be read at {source.Description}: call read_guide again.", true);
        }

        string body = await InlineAsync(content, source, path, StripFrontMatter(text), 0, cancellationToken).ConfigureAwait(false);
        return ($"{Lead(source)}{body.Trim()}\n\nSource: {path} at {source.Description}, {content.Origin(source.Repository, source.Commit)}", false);
    }

    // Every page the directories hold at the source's commit, or null when this content can't list them there.
    private static List<string>? Paths(IVersionedContent content, GuideSource source)
    {
        List<string> paths = [];

        foreach (string directory in Directories)
        {
            if (content.ListPages(source.Repository, source.Commit, directory) is not { } pages)
            {
                return null;
            }

            paths.AddRange(pages);
        }

        return paths;
    }

    private static string Missing(IVersionedContent content, GuideSource source) =>
        $"{Lead(source)}The guide pages are missing for {source.Description}: they are {content.Origin(source.Repository, source.Commit)}.";

    private static string Lead(GuideSource source) => source.Note.Length > 0 ? $"{source.Note}\n\n" : string.Empty;

    // docs/guide/styles/index.md is guide/styles, as the site serves it.
    private static string Id(string path)
    {
        string id = path["docs/".Length..^".md".Length];
        return id.EndsWith("/index", StringComparison.Ordinal) ? id[..^"/index".Length] : id;
    }

    private static string Normalize(string page)
    {
        string id = page.Trim().Replace('\\', '/');

        if (id.StartsWith(SiteUrl, StringComparison.OrdinalIgnoreCase))
        {
            id = id[SiteUrl.Length..];
        }

        // A site URL can end in an anchor or a query, which name no page.
        int end = id.IndexOfAny(['#', '?']);
        id = (end < 0 ? id : id[..end]).Trim('/');

        if (id.StartsWith("docs/", StringComparison.OrdinalIgnoreCase))
        {
            id = id["docs/".Length..];
        }

        if (id.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || id.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            id = id[..id.LastIndexOf('.')];
        }

        return id.EndsWith("/index", StringComparison.OrdinalIgnoreCase) ? id[..^"/index".Length] : id;
    }

    // The front matter's title and description, falling back to the first heading for the title.
    private static (string? Title, string? Description) Header(string page)
    {
        page = page.Replace("\r\n", "\n", StringComparison.Ordinal);
        Match front = FrontMatter().Match(page);
        string? title = front.Success ? Field(front.Value, "title") : null;
        string? description = front.Success ? Field(front.Value, "description") : null;
        title ??= FirstHeading().Match(page) is { Success: true } heading ? heading.Groups[1].Value.Trim() : null;
        return (title, description?.TrimEnd('.'));
    }

    private static string? Field(string frontMatter, string name) =>
        Regex.Match(frontMatter, $@"^{name}:[ \t]*(.+?)[ \t]*$", RegexOptions.Multiline, TimeSpan.FromSeconds(1)) is { Success: true } field
            ? field.Groups[1].Value.Trim('"', '\'')
            : null;

    private static string StripFrontMatter(string page) => FrontMatter().Replace(page.Replace("\r\n", "\n", StringComparison.Ordinal), string.Empty, 1);

    // The site builds pages from shared parts with <!--@include: path-->; an agent needs the parts in place.
    private static async Task<string> InlineAsync(
        IVersionedContent content, GuideSource source, string path, string page, int depth, CancellationToken cancellationToken)
    {
        StringBuilder text = new();
        int last = 0;

        foreach (Match include in Include().Matches(page))
        {
            text.Append(page, last, include.Index - last);
            last = include.Index + include.Length;
            string? target = depth < MaxIncludeDepth ? IncludedPath(path, include.Groups[1].Value) : null;
            VersionedFile file = target is null
                ? VersionedFile.Absent
                : await content.GetAsync(source.Repository, source.Commit, target, cancellationToken).ConfigureAwait(false);

            text.Append(target is not null && file.Text is { } part
                ? (await InlineAsync(content, source, target, StripFrontMatter(part), depth + 1, cancellationToken).ConfigureAwait(false)).Trim()
                : $"(The included part {include.Groups[1].Value} is missing.)");
        }

        return text.Append(page, last, page.Length - last).ToString();
    }

    // An include's path from the repository root, kept inside docs/.
    private static string? IncludedPath(string page, string include)
    {
        List<string> parts = [.. page.Split('/')[..^1]];

        foreach (string part in include.Trim().Split('/'))
        {
            switch (part)
            {
                case "" or ".":
                    continue;
                case "..":
                    if (parts.Count <= 1)
                    {
                        return null;
                    }

                    parts.RemoveAt(parts.Count - 1);
                    continue;
                default:
                    parts.Add(part);
                    continue;
            }
        }

        string path = string.Join('/', parts);
        return path.StartsWith("docs/", StringComparison.Ordinal) && path.EndsWith(".md", StringComparison.Ordinal) ? path : null;
    }

    [GeneratedRegex(@"\A---\n.*?\n---\n", RegexOptions.Singleline)]
    private static partial Regex FrontMatter();

    [GeneratedRegex(@"^#[ \t]+(.+)$", RegexOptions.Multiline)]
    private static partial Regex FirstHeading();

    [GeneratedRegex(@"<!--\s*@include:\s*([^\s>]+?)\s*-->")]
    private static partial Regex Include();
}
