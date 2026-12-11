using System.Text.RegularExpressions;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>Pulls the parts an agent needs out of the library's Markdown documentation pages.</summary>
internal static partial class DocsPage
{
    // Every C# code block on the page, fences included.
    internal static IReadOnlyList<string> CSharpBlocks(string page) =>
        [.. CSharpFence().Matches(Normalize(page)).Select(static m => m.Value.Trim())];

    // The body under the first heading titled heading, up to the next heading at its level or above.
    // A # line inside a code fence, such as a shell comment, is not a heading.
    internal static string? Section(string page, string heading)
    {
        string[] lines = Normalize(page).Split('\n');
        int[] levels = HeadingLevels(lines);
        int start = Enumerable.Range(0, lines.Length)
            .FirstOrDefault(i => levels[i] > 0 && lines[i].TrimStart('#').Trim().Equals(heading, StringComparison.OrdinalIgnoreCase), -1);

        if (start < 0)
        {
            return null;
        }

        int end = Array.FindIndex(levels, start + 1, l => l > 0 && l <= levels[start]);
        string text = string.Join('\n', lines[(start + 1)..(end < 0 ? lines.Length : end)]).Trim();
        return text.Length > 0 ? text : null;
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

    [GeneratedRegex(@"^```csharp[^\n]*\n.*?^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex CSharpFence();

    [GeneratedRegex(@"^:::[ \t]*\w+.*?^:::[ \t]*$", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Container();
}
