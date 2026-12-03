using System.Globalization;
using System.Text;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>One part of an answer, with the versioned source it came from.</summary>
/// <param name="Title">What the part covers, such as <c>Parameters</c>.</param>
/// <param name="Text">The content, or <see langword="null"/> when the source lacks it or could not be read.</param>
/// <param name="Source">The file and version the content comes from, or would have come from.</param>
/// <param name="Unreadable">Whether the source could not be read, so nothing is known about this part.</param>
internal sealed record GuidanceSection(string Title, string? Text, string Source, bool Unreadable = false)
{
    /// <summary>Whether the version's source lacks this part.</summary>
    public bool IsMissing => Text is null && !Unreadable;
}

/// <summary>An answer about one indicator, built only from one library version's content.</summary>
/// <param name="Id">The indicator id asked about.</param>
/// <param name="Version">The library version the answer describes.</param>
/// <param name="Sections">Each part of the answer, in reading order.</param>
internal sealed record IndicatorGuidance(string Id, string Version, IReadOnlyList<GuidanceSection> Sections)
{
    /// <summary>The section titled <paramref name="title"/>.</summary>
    /// <param name="title">A section title, such as <c>Examples</c>.</param>
    /// <exception cref="KeyNotFoundException">No section has that title.</exception>
    public GuidanceSection this[string title] =>
        Sections.FirstOrDefault(s => s.Title == title) ?? throw new KeyNotFoundException($"No section is titled '{title}'.");

    /// <summary>The answer as Markdown an agent can relay, naming the source of every section.</summary>
    public string Markdown
    {
        get {
            StringBuilder text = new($"# {Id} in {ResolvedVersionFinder.PackageId} {Version}\n");

            foreach (GuidanceSection section in Sections)
            {
                text.Append(CultureInfo.InvariantCulture, $"\n## {section.Title}\n\n")
                    .Append(section switch {
                        { Text: { } content } => content,
                        { Unreadable: true } => "The source below could not be read, so this part is unknown. No other version's content is used in its place.",
                        _ => "Missing from this version's source below. No other version's content is used in its place.",
                    })
                    .Append(CultureInfo.InvariantCulture, $"\n\nSource: {section.Source}\n");
            }

            return text.ToString();
        }
    }
}
