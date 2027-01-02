using System.Net;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>The ways the library ships an indicator, as the catalog and the pages' style containers name them.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<IndicatorStyle>))]
internal enum IndicatorStyle
{
    /// <summary>A method over a full collection of bars.</summary>
    Series = 0,

    /// <summary>A list that adds bars one at a time, in order.</summary>
    Buffer = 1,

    /// <summary>A hub for live bars, which can arrive late or be revised.</summary>
    Stream = 2,
}

/// <summary>One paragraph, list, or C# code block of a documentation page.</summary>
/// <param name="Section">The title of the page section it is in.</param>
/// <param name="Style">The indicator style it is about, or <see langword="null"/> when it is about all of them.</param>
/// <param name="Note">The title of the warning or tip it is in, or <see langword="null"/>.</param>
/// <param name="Text">Its Markdown, code fences included.</param>
/// <param name="IsCode">Whether it is a C# code block.</param>
internal sealed record PageBlock(string Section, IndicatorStyle? Style, string? Note, string Text, bool IsCode);

/// <summary>Pulls the parts an agent needs out of the library's Markdown documentation pages.</summary>
internal static partial class DocsPage
{
    // The page's blocks in order, each with its top-level section, the indicator style its ::: container names, and the
    // other container around it, such as a warning. Table rows, components, and the site's own links are left out.
    internal static IReadOnlyList<PageBlock> StyledBlocks(string page)
    {
        List<PageBlock> blocks = [];
        List<string> current = [];
        Stack<(IndicatorStyle? Style, string? Note)> open = new();
        string section = string.Empty;
        bool fenced = false;
        bool csharp = false;

        foreach (string line in FrontMatter().Replace(Normalize(page), string.Empty).Split('\n'))
        {
            if (IsFence(line))
            {
                if (!fenced)
                {
                    Flush(isCode: false);
                    csharp = line.Trim().StartsWith("```csharp", StringComparison.Ordinal);
                }

                fenced = !fenced;
                current.Add(line);

                if (!fenced)
                {
                    Flush(isCode: true);
                }
            }
            else if (fenced)
            {
                current.Add(line);
            }
            else if (ContainerOpening().Match(line) is { Success: true } opening)
            {
                Flush(isCode: false);
                string kind = opening.Groups["kind"].Value;
                string title = opening.Groups["title"].Value.Trim();
                open.Push(Enum.TryParse(kind, ignoreCase: true, out IndicatorStyle style)
                    ? (style, null)
                    : (null, title.Length > 0 ? title : kind));
            }
            else if (line.Trim() == ":::")
            {
                Flush(isCode: false);
                open.TryPop(out _);
            }
            else if (HeadingLevel(line) is > 0 and int level)
            {
                Flush(isCode: false);
                section = level <= 2 ? line.TrimStart('#').Trim() : section;
            }
            else if (line.Trim().Length == 0)
            {
                Flush(isCode: false);
            }
            else if (!PageFurniture().IsMatch(line))
            {
                current.Add(line);
            }
        }

        Flush(isCode: false);
        return blocks;

        void Flush(bool isCode)
        {
            if (current.Count > 0 && (!isCode || csharp))
            {
                blocks.Add(new PageBlock(
                    section,
                    open.Select(static c => c.Style).FirstOrDefault(static s => s is not null),
                    open.Select(static c => c.Note).FirstOrDefault(static n => n is not null),
                    string.Join('\n', current).Trim(),
                    isCode));
            }

            current.Clear();
        }
    }

    // The front matter's description, which says what the page's indicator measures.
    internal static string? Description(string page) =>
        FrontMatter().Match(Normalize(page)) is { Success: true } front
        && DescriptionField().Match(front.Value) is { Success: true } field
            ? WebUtility.HtmlDecode(field.Groups[1].Value.Trim('"', '\''))
            : null;

    // The body under the first heading titled heading, up to the next heading at its level or above.
    // A # line inside a code fence, such as a shell comment, is not a heading.
    internal static string? Section(string page, string heading)
    {
        string[] lines = Normalize(page).Split('\n');
        return SectionLines(lines, heading) is { } section && string.Join('\n', lines[(section.Start + 1)..section.End]).Trim() is { Length: > 0 } text
            ? text
            : null;
    }

    // The first line of a section, its heading, and the line after its last.
    private static (int Start, int End)? SectionLines(string[] lines, string heading)
    {
        int[] levels = HeadingLevels(lines);
        int start = Enumerable.Range(0, lines.Length)
            .FirstOrDefault(i => levels[i] > 0 && lines[i].TrimStart('#').Trim().Equals(heading, StringComparison.OrdinalIgnoreCase), -1);

        if (start < 0)
        {
            return null;
        }

        int end = Array.FindIndex(levels, start + 1, l => l > 0 && l <= levels[start]);
        return (start, end < 0 ? lines.Length : end);
    }

    // The page without the heading titled heading and its body.
    internal static string WithoutSection(string page, string heading)
    {
        string[] lines = Normalize(page).Split('\n');
        return SectionLines(lines, heading) is { } section
            ? string.Join('\n', [.. lines[..section.Start], .. lines[section.End..]]).Trim()
            : string.Join('\n', lines).Trim();
    }

    // Every VitePress ::: container whose text mentions word.
    internal static IReadOnlyList<string> Containers(string page, string word) =>
        [.. Container().Matches(Normalize(page)).Select(m => m.Value.Trim()).Where(c => c.Contains(word, StringComparison.OrdinalIgnoreCase))];

    // Paragraphs naming any term as a whole word, labelled with their heading; a code block counts as one paragraph.
    internal static IReadOnlyList<string> Mentions(string page, IReadOnlyCollection<string> terms)
    {
        List<string> found = [];
        string heading = string.Empty;

        foreach (string block in Blocks(Normalize(page)))
        {
            if (HeadingLevel(block) > 0 && !block.Contains('\n', StringComparison.Ordinal))
            {
                heading = block.TrimStart('#').Trim();
                continue;
            }

            if (terms.Any(t => Regex.IsMatch(block, $@"(?<![\w-]){Regex.Escape(t)}(?![\w-])", RegexOptions.None, TimeSpan.FromSeconds(1))))
            {
                found.Add(heading.Length > 0 ? $"From \"{heading}\":\n\n{block}" : block);
            }
        }

        return found;
    }

    // Each line's heading level, or 0 for a line that isn't a heading or sits inside a code fence.
    private static int[] HeadingLevels(string[] lines)
    {
        int[] levels = new int[lines.Length];
        bool fenced = false;

        for (int i = 0; i < lines.Length; i++)
        {
            fenced ^= IsFence(lines[i]);
            levels[i] = fenced ? 0 : HeadingLevel(lines[i]);
        }

        return levels;
    }

    private static bool IsFence(string line) => line.TrimStart().StartsWith("```", StringComparison.Ordinal);

    // Paragraphs split on blank lines, except inside a code fence.
    private static IEnumerable<string> Blocks(string page)
    {
        List<string> current = [];
        bool fenced = false;

        foreach (string line in page.Split('\n'))
        {
            fenced ^= IsFence(line);

            if (!fenced && line.Trim().Length == 0)
            {
                if (current.Count > 0)
                {
                    yield return string.Join('\n', current);
                    current.Clear();
                }

                continue;
            }

            current.Add(line);
        }

        if (current.Count > 0)
        {
            yield return string.Join('\n', current);
        }
    }

    private static int HeadingLevel(string line)
    {
        int level = 0;

        while (level < line.Length && line[level] == '#')
        {
            level++;
        }

        return level is > 0 and <= 6 && level < line.Length && line[level] == ' ' ? level : 0;
    }

    private static string Normalize(string page) => page.Replace("\r\n", "\n", StringComparison.Ordinal);

    [GeneratedRegex(@"\A---\n.*?\n---\n", RegexOptions.Singleline)]
    private static partial Regex FrontMatter();

    [GeneratedRegex(@"^description:[ \t]*(.+?)[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex DescriptionField();

    [GeneratedRegex(@"^ {0,3}:::[ \t]*(?<kind>\w+)(?<title>.*)$")]
    private static partial Regex ContainerOpening();

    // Tables, components, includes, "See [...]" links, and a one-sentence lead-in to a code block. A longer paragraph that
    // ends in a colon says more than what the code is.
    [GeneratedRegex(@"^\s*(?:\||<|See \[)|^(?:[^.!?]|[.!?](?!\s))*:\s*$")]
    private static partial Regex PageFurniture();

    [GeneratedRegex(@"^:::[ \t]*\w+.*?^:::[ \t]*$", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Container();
}
