using System.Globalization;
using System.Text;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>One public or protected member of a library version.</summary>
/// <param name="Type">The type that declares it.</param>
/// <param name="Name">Its name, which overloads share.</param>
/// <param name="Signature">Its C# declaration.</param>
/// <param name="Obsolete">The message of its <c>[Obsolete]</c> attribute, or <see langword="null"/> when it has none.</param>
/// <param name="ObsoleteIsError">Whether that attribute makes using the member a compile error.</param>
internal sealed record PublicMember(string Type, string Name, string Signature, string? Obsolete, bool ObsoleteIsError);

/// <summary>Writes what changed in the library's catalog and public members between two versions, from the two packages.</summary>
internal static class VersionComparison
{
    private const string ReleasesUrl = "https://github.com/facioquo/stock-indicators-dotnet/releases/tag/";
    private const string SiteUrl = "https://dotnet.stockindicators.dev/";
    private const int MaxListedMembers = 10;

    /// <summary>The differences as Markdown, each section naming what it compared.</summary>
    /// <param name="old">The version upgraded from.</param>
    /// <param name="current">The version upgraded to.</param>
    /// <param name="query">Keeps only indicators, types, and members whose name contains it; <see langword="null"/> keeps all.</param>
    internal static string Write(LibraryGuidance old, LibraryGuidance current, string? query)
    {
        string from = old.Package.Version;
        string to = current.Package.Version;
        IReadOnlyDictionary<string, string> oldIndicators = old.IndicatorNames;
        IReadOnlyDictionary<string, string> newIndicators = current.IndicatorNames;
        List<PublicMember> oldMembers = [.. old.PublicMembers.Where(m => Keeps(m.Type, m.Name))];
        List<PublicMember> newMembers = [.. current.PublicMembers.Where(m => Keeps(m.Type, m.Name))];
        HashSet<(string, string)> oldSignatures = [.. oldMembers.Select(static m => (m.Type, m.Signature))];
        HashSet<(string, string)> newSignatures = [.. newMembers.Select(static m => (m.Type, m.Signature))];
        HashSet<(string, string)> compiled = [.. oldMembers.Where(static m => !m.ObsoleteIsError).Select(static m => (m.Type, m.Signature))];
        HashSet<(string, string)> alreadyObsolete = [.. oldMembers.Where(static m => m.Obsolete is not null).Select(static m => (m.Type, m.Signature))];

        StringBuilder text = new($"# {ResolvedVersionFinder.PackageId} {from} to {to}{(query is null ? string.Empty : $", names containing \"{query}\"")}\n");

        HashSet<string> newTypes = [.. current.PublicMembers.Select(static m => m.Type)];
        List<PublicMember> gone = [.. oldMembers.Where(m => !newSignatures.Contains((m.Type, m.Signature)))];
        List<PublicMember> readOnly = [.. gone.Where(m => ReadOnly(m.Signature) is { } signature && newSignatures.Contains((m.Type, signature)))];

        Section("Removed types and members, which break code that uses them", Removed(
            gone.Where(m => !newMembers.Exists(n => n.Type == m.Type && n.Name == m.Name)), newTypes));
        Section("Changed signatures, which can break code", Changed(
            gone.Except(readOnly).Where(m => newMembers.Exists(n => n.Type == m.Type && n.Name == m.Name)),
            m => newMembers.Where(n => n.Type == m.Type && n.Name == m.Name && !oldSignatures.Contains((n.Type, n.Signature)))));
        Section("Properties that can no longer be set, such as in an object initializer", ByType(readOnly));
        Section("Obsolete members that no longer compile", newMembers
            .Where(m => m.ObsoleteIsError && compiled.Contains((m.Type, m.Signature)))
            .Select(ObsoleteLine));
        Section("Newly obsolete members", newMembers
            .Where(m => m is { Obsolete: not null, ObsoleteIsError: false } && !alreadyObsolete.Contains((m.Type, m.Signature)))
            .Select(ObsoleteLine));
        Section("Changed parameter ranges and defaults in the catalog", RangeChanges(old, current)
            .Where(c => query is null || old.IndicatorMatches(c.Id, query) || current.IndicatorMatches(c.Id, query))
            .Select(static c => c.Text));
        Section("Removed indicators", Missing(old, newIndicators));
        Section("New indicators", Missing(current, oldIndicators));
        Section("New members", ByType(newMembers
            .Where(m => m.Obsolete is null && !oldSignatures.Contains((m.Type, m.Signature))
                && !oldMembers.Exists(o => o.Type == m.Type && o.Name == m.Name && !newSignatures.Contains((o.Type, o.Signature))))));

        return text.Append(CultureInfo.InvariantCulture, $"\nSignatures don't show changes in calculated values. Read the release notes for those, for {to} and each version between: {ReleasesUrl}{to}")
            .Append(from.Split('.')[0] == to.Split('.')[0] ? string.Empty : $"\nThe major version changed. Read its migration guide: page migration/v{to.Split('.')[0]} in read_guide once a project restores {to}, or {SiteUrl}migration/v{to.Split('.')[0]}")
            .Append(CultureInfo.InvariantCulture, $"\n\nSource: the catalogs and the public and protected members of {old.Package.Folder} (lib/{old.Framework}) and {current.Package.Folder} (lib/{current.Framework})")
            .ToString();

        bool Keeps(string type, string name) => query is null
            || type.Contains(query, StringComparison.OrdinalIgnoreCase)
            || name.Contains(query, StringComparison.OrdinalIgnoreCase);

        IEnumerable<string> Missing(LibraryGuidance there, IReadOnlyDictionary<string, string> here) => there.IndicatorNames
            .Where(i => !here.ContainsKey(i.Key) && (query is null || there.IndicatorMatches(i.Key, query)))
            .Select(static i => $"- {i.Key}: {i.Value}");

        void Section(string title, IEnumerable<string> lines)
        {
            string body = string.Join('\n', lines);
            text.Append(CultureInfo.InvariantCulture, $"\n## {title}\n\n{(body.Length > 0 ? body : "None.")}\n");
        }
    }

    // A removed type is one line unless its members name different replacements. The type that held the v2 methods names one
    // for each, too many to list, so its line says how to ask for one.
    private static IEnumerable<string> Removed(IEnumerable<PublicMember> gone, HashSet<string> remainingTypes) => gone
        .GroupBy(static m => m.Type, StringComparer.Ordinal)
        .SelectMany(type => {
            string[] names = [.. type.Select(static m => m.Name).Distinct(StringComparer.Ordinal)];
            int messages = type.Select(static m => m.Obsolete).Distinct(StringComparer.Ordinal).Count();

            return remainingTypes.Contains(type.Key) || (messages > 1 && names.Length <= MaxListedMembers)
                ? names.Select(name => RemovedLine($"{type.Key}.{name}", type.First(m => m.Name == name).Obsolete))
                : [messages > 1
                    ? $"- `{type.Key}`, with {names.Length} members such as `{names[0]}`, whose replacements differ: pass a member's name as query to see its own."
                    : RemovedLine(type.Key, type.First().Obsolete)];
        });

    private static string ObsoleteLine(PublicMember member) =>
        $"- `{member.Type}`: `{member.Signature}`. {(member.Obsolete is { Length: > 0 } message ? message : "No replacement is named.")}";

    private static string RemovedLine(string name, string? obsolete) =>
        $"- `{name}`{(string.IsNullOrEmpty(obsolete) ? string.Empty : $": {obsolete}")}";

    // Overloads share a name, so what replaced a signature is every new one with its name.
    private static IEnumerable<string> Changed(IEnumerable<PublicMember> gone, Func<PublicMember, IEnumerable<PublicMember>> replacements) => gone
        .GroupBy(static m => (m.Type, m.Name))
        .Select(group => {
            string now = Signatures(replacements(group.First()));
            return $"- `{group.Key.Type}`: {Signatures(group)} {(now.Length > 0 ? $"is now {now}" : "was removed; other overloads remain")}";
        });

    private static IEnumerable<string> ByType(IEnumerable<PublicMember> members) => members
        .GroupBy(static m => m.Type, StringComparer.Ordinal)
        .Select(static g => $"- `{g.Key}`: {string.Join(", ", g.Select(static m => m.Name).Distinct(StringComparer.Ordinal))}");

    private static string Signatures(IEnumerable<PublicMember> members) => string.Join(", ", members.Select(static m => $"`{m.Signature}`"));

    // The signature a settable property has once its setter is gone, or null for anything else.
    private static string? ReadOnly(string signature) =>
        signature.EndsWith("init; }", StringComparison.Ordinal) || signature.EndsWith("set; }", StringComparison.Ordinal)
            ? signature.Replace("init; }", "}", StringComparison.Ordinal).Replace("set; }", "}", StringComparison.Ordinal)
            : null;

    private static IEnumerable<(string Id, string Text)> RangeChanges(LibraryGuidance old, LibraryGuidance current)
    {
        Dictionary<(string Id, string Parameter), string> before = old.CatalogRanges;

        return current.CatalogRanges
            .Where(now => before.TryGetValue(now.Key, out string? was) && was != now.Value)
            .Select(now => (now.Key.Id, $"- {now.Key.Id} `{now.Key.Parameter}`: {before[now.Key]}, now {now.Value}"));
    }
}

/// <summary>Orders NuGet versions: by number, then a prerelease before its release, then by prerelease label.</summary>
internal sealed class NuGetVersionComparer : IComparer<string>
{
    internal static readonly NuGetVersionComparer Instance = new();

    /// <inheritdoc/>
    public int Compare(string? x, string? y)
    {
        (Version xCore, string[] xLabels) = Parse(x);
        (Version yCore, string[] yLabels) = Parse(y);
        int order = xCore.CompareTo(yCore);

        if (order != 0)
        {
            return order;
        }

        // A release has no labels and comes after its prereleases.
        if (xLabels.Length == 0 || yLabels.Length == 0)
        {
            return yLabels.Length.CompareTo(xLabels.Length);
        }

        order = xLabels.Zip(yLabels, CompareLabels).FirstOrDefault(static o => o != 0);
        return order != 0 ? order : xLabels.Length.CompareTo(yLabels.Length);
    }

    private static int CompareLabels(string x, string y) =>
        (int.TryParse(x, CultureInfo.InvariantCulture, out int a), int.TryParse(y, CultureInfo.InvariantCulture, out int b)) switch {
            (true, true) => a.CompareTo(b),
            (true, false) => -1,
            (false, true) => 1,
            _ => string.Compare(x, y, StringComparison.OrdinalIgnoreCase),
        };

    private static (Version Core, string[] Labels) Parse(string? version)
    {
        string[] parts = (version ?? string.Empty).Split('+', 2)[0].Split('-', 2);
        Version core = Version.TryParse(parts[0], out Version? parsed) ? parsed : new Version(0, 0);
        return (new Version(core.Major, core.Minor, Math.Max(core.Build, 0), Math.Max(core.Revision, 0)), parts.Length == 2 ? parts[1].Split('.') : []);
    }
}
