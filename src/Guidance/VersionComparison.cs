using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>One public or protected member of a library version.</summary>
/// <param name="Type">The type that declares it.</param>
/// <param name="Name">Its name, which overloads share.</param>
/// <param name="Signature">Its C# declaration.</param>
/// <param name="Modifiers">What <see cref="CSharpSignature.Modifiers"/> says of it, which <paramref name="Signature"/> leaves out.</param>
/// <param name="Obsolete">The message of its <c>[Obsolete]</c> attribute, or <see langword="null"/> when it has none.</param>
/// <param name="ObsoleteIsError">Whether that attribute makes using the member a compile error.</param>
internal sealed record PublicMember(string Type, string Name, string Signature, string Modifiers, string? Obsolete, bool ObsoleteIsError);

/// <summary>One public type of a library version.</summary>
/// <param name="Kind">What <see cref="CSharpSignature.Kind"/> says of it.</param>
/// <param name="Obsolete">The message of its <c>[Obsolete]</c> attribute, or <see langword="null"/> when it has none.</param>
/// <param name="Bases">Every type it derives from and interface it implements, with type arguments.</param>
/// <param name="Inherited">The signatures of the members those base types give it.</param>
/// <param name="ToSupply">The members of its base types that a type deriving from it, or an object initializer, must supply.</param>
internal sealed record PublicType(
    string Kind, string? Obsolete, HashSet<string> Bases, HashSet<string> Inherited, HashSet<(string Base, string Signature)> ToSupply);

/// <summary>What a library version offers a consumer's code.</summary>
/// <param name="Members">Its types' public and protected members.</param>
/// <param name="Types">Its public types by name.</param>
internal sealed record PublicCode(IReadOnlyList<PublicMember> Members, IReadOnlyDictionary<string, PublicType> Types);

/// <summary>Writes what changed in the library's catalog and public members between two versions, from the two packages.</summary>
internal static partial class VersionComparison
{
    private const string ReleasesUrl = "https://github.com/facioquo/stock-indicators-dotnet/releases/tag/";
    private const string SiteUrl = "https://dotnet.stockindicators.dev/";
    private const int MaxListedMembers = 10;
    private const int MaxQuotedNotes = 8_000;

    /// <summary>The differences as Markdown, each section naming what it compared.</summary>
    /// <param name="old">The version upgraded from.</param>
    /// <param name="current">The version upgraded to.</param>
    /// <param name="query">Keeps only indicators, types, and members whose name contains it; <see langword="null"/> keeps all.</param>
    internal static string Write(LibraryGuidance old, LibraryGuidance current, string? query)
    {
        string from = old.Package.Version;
        string to = current.Package.Version;
        string major = to.Split('.')[0];

        return new StringBuilder($"# {ResolvedVersionFinder.PackageId} {from} to {to}{(query is null ? string.Empty : $", names containing \"{query}\"")}\n")
            .Append(CodeChanges(old.PublicCode, current.PublicCode, query))
            .Append(Section("Changed parameter ranges and defaults in the catalog", RangeChanges(old, current)
                .Where(c => query is null || old.IndicatorMatches(c.Id, query) || current.IndicatorMatches(c.Id, query))
                .Select(static c => c.Text)))
            .Append(Section("Removed indicators", Missing(old, current)))
            .Append(Section("New indicators", Missing(current, old)))
            .Append(CultureInfo.InvariantCulture, $"\nSignatures don't show changes in calculated values. Read the release notes for those, for {to} and each version between: {ReleasesUrl}{to}")
            .Append(from.Split('.')[0] == major ? string.Empty : $"\nThe major version changed. Read its migration guide: page migration/v{major} in read_guide once a project restores {to}, or {SiteUrl}migration/v{major}")
            .Append(ReleaseNotes(current.Package, query))
            .Append(CultureInfo.InvariantCulture, $"\n\nSource: the catalogs and the public and protected members of {old.Package.Folder} (lib/{old.Framework}) and {current.Package.Folder} (lib/{current.Framework})")
            .ToString();

        IEnumerable<string> Missing(LibraryGuidance there, LibraryGuidance here) => there.IndicatorNames
            .Where(i => !here.IndicatorNames.ContainsKey(i.Key) && (query is null || there.IndicatorMatches(i.Key, query)))
            .Select(static i => $"- {i.Key}: {i.Value}");
    }

    /// <summary>The version's own release notes, quoted, without the part about this server.</summary>
    /// <param name="package">The version upgraded to.</param>
    /// <param name="query">When set, the notes are only pointed to, because they can't be narrowed to a name.</param>
    internal static string ReleaseNotes(LibraryPackage package, string? query)
    {
        // The release workflow puts the page's link first, and alone when it has no text to carry.
        string notes = DocsPage.WithoutSection(ReleasePageLine().Replace(package.ReleaseNotes ?? string.Empty, string.Empty), "Guidance server");

        if (notes.Length == 0)
        {
            return string.Empty;
        }

        if (query is not null)
        {
            return $"\nThe package carries the release notes of {package.Version}: omit query to read them here.";
        }

        bool isCut = notes.Length > MaxQuotedNotes;
        string quoted = isCut ? notes[..Math.Max(notes.LastIndexOf('\n', MaxQuotedNotes), 0)].TrimEnd() : notes;
        return $"\n\n## Release notes of {package.Version}, quoted from its package\n\n> {quoted.Replace("\n", "\n> ", StringComparison.Ordinal)}\n"
            + (isCut ? $"\nThe notes go on: read the rest at {ReleasesUrl}{package.Version}\n" : string.Empty);
    }

    [GeneratedRegex(@"\ARelease page: \S+\s*")]
    private static partial Regex ReleasePageLine();

    /// <summary>What changed in the types and members a consumer's code can use, as Markdown sections.</summary>
    /// <param name="old">What the version upgraded from offers.</param>
    /// <param name="current">What the version upgraded to offers.</param>
    /// <param name="query">Keeps only types and members whose name contains it; <see langword="null"/> keeps all.</param>
    internal static string CodeChanges(PublicCode old, PublicCode current, string? query)
    {
        List<PublicMember> oldMembers = [.. old.Members.Where(m => Keeps(m.Type, m.Name))];
        List<PublicMember> newMembers = [.. current.Members.Where(m => Keeps(m.Type, m.Name))];
        Dictionary<(string, string), PublicMember> before = BySignature(oldMembers);
        Dictionary<(string, string), PublicMember> after = BySignature(newMembers);
        HashSet<(string, string)> newNames = [.. newMembers.Select(static m => (m.Type, m.Name))];

        // A member that moved to a base type is still there for the code that uses it.
        List<PublicMember> gone = [.. oldMembers.Where(m => !after.ContainsKey((m.Type, m.Signature)) && !Inherits(current, m))];
        List<PublicMember> added = [.. newMembers.Where(m => !before.ContainsKey((m.Type, m.Signature)) && !Inherits(old, m))];
        List<PublicMember> readOnly = [.. gone.Where(m => ReadOnly(m.Signature) is { } signature && after.ContainsKey((m.Type, signature)))];
        HashSet<(string, string)> replaced = [.. gone.Select(static m => (m.Type, m.Name))];
        List<PublicMember> demanded = [.. added.Where(m => old.Types.ContainsKey(m.Type) && !replaced.Contains((m.Type, m.Name))
            && (m.Modifiers.Contains("abstract", StringComparison.Ordinal) || m.Modifiers.Contains("required", StringComparison.Ordinal)))];
        List<(PublicMember Old, PublicMember New)> kept = [.. newMembers
            .Where(m => before.ContainsKey((m.Type, m.Signature)))
            .Select(m => (before[(m.Type, m.Signature)], m))];

        List<(string Name, PublicType Old, PublicType New)> types = [.. old.Types
            .Where(t => current.Types.ContainsKey(t.Key) && Keeps(t.Key, t.Key))
            .Select(t => (t.Key, t.Value, current.Types[t.Key]))];

        return string.Concat(
            Section("Removed types and members, which break code that uses them",
                Removed(gone.Where(m => !newNames.Contains((m.Type, m.Name))), current.Types)
                    .Concat(old.Types
                        .Where(t => !current.Types.ContainsKey(t.Key) && Keeps(t.Key, t.Key) && !gone.Exists(m => m.Type == t.Key))
                        .Select(static t => RemovedLine(t.Key, t.Value.Obsolete)))),
            Section("Base types and interfaces that types no longer have", types
                .SelectMany(t => t.Old.Bases.Except(t.New.Bases)
                    .Where(b => !old.Types.ContainsKey(SimpleName(b)) || current.Types.ContainsKey(SimpleName(b)))
                    .Order(StringComparer.Ordinal)
                    .Select(b => (t.Name, Lost: b, Now: t.New.Bases.Except(t.Old.Bases).FirstOrDefault(n => SimpleName(n) == SimpleName(b)))))
                .Select(static t => $"- `{t.Name}`: `{t.Lost}`{(t.Now is null ? string.Empty : $" is now `{t.Now}`")}")),
            Section("Changed signatures, which can break code", Changed(
                gone.Except(readOnly).Where(m => newNames.Contains((m.Type, m.Name))),
                m => added.Where(n => n.Type == m.Type && n.Name == m.Name))),
            Section("Changed modifiers, which can break code", types
                // A class that loses a modifier can still be used as it was.
                .Where(static t => t.Old.Kind != t.New.Kind && (t.New.Kind != "class" || !t.Old.Kind.EndsWith(" class", StringComparison.Ordinal)))
                .Select(static t => $"- `{t.Name}`: `{t.Old.Kind}` is now `{t.New.Kind}`")
                .Concat(kept
                    .Where(static m => Breaks(m.Old.Modifiers, m.New.Modifiers))
                    .Select(static m => $"- `{m.New.Type}`: `{m.Old.Modifiers}{m.Old.Signature}` is now `{m.New.Modifiers}{m.New.Signature}`"))),
            Section("New members that derived classes, implementers, or object initializers must supply", demanded
                .Select(static m => $"- `{m.Type}`: `{m.Modifiers}{m.Signature}`")
                .Concat(types.SelectMany(t => t.New.ToSupply
                    .Where(m => !t.Old.Bases.Any(b => SimpleName(b) == SimpleName(m.Base))
                        && !t.Old.ToSupply.Any(o => o.Signature == m.Signature)
                        && !old.Members.Any(o => o.Type == t.Name && o.Signature == m.Signature))
                    .OrderBy(static m => m.Signature, StringComparer.Ordinal)
                    .Select(m => $"- `{t.Name}`: `{m.Signature}`, from its new base `{m.Base}`")))),
            Section("Properties that can no longer be set, such as in an object initializer", ByType(readOnly)),
            Section("Obsolete members that no longer compile", kept
                .Where(static m => m.New.ObsoleteIsError && !m.Old.ObsoleteIsError)
                .Select(static m => ObsoleteLine(m.New))),
            Section("Newly obsolete members", newMembers
                .Where(m => m is { Obsolete: not null, ObsoleteIsError: false }
                    && !(before.TryGetValue((m.Type, m.Signature), out PublicMember? was) && was.Obsolete is not null))
                .Select(ObsoleteLine)),
            Section("New members", ByType(added.Except(demanded)
                .Where(m => m.Obsolete is null && !replaced.Contains((m.Type, m.Name))))));

        bool Keeps(string type, string name) => query is null
            || type.Contains(query, StringComparison.OrdinalIgnoreCase)
            || name.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private static string SimpleName(string type) => type.Split('<')[0];

    // Code that used a member as it was still can once the member is virtual or no longer required.
    private static bool Breaks(string before, string after)
    {
        string was = after.Contains("required ", StringComparison.Ordinal) ? before : before.Replace("required ", string.Empty, StringComparison.Ordinal);
        return was != after && (was, after) is not (("" or "abstract "), "virtual ");
    }

    private static bool Inherits(PublicCode code, PublicMember member) =>
        code.Types.TryGetValue(member.Type, out PublicType? type) && type.Inherited.Contains(member.Signature);

    // Types that differ only in their type parameters share a name, and so can their members.
    private static Dictionary<(string, string), PublicMember> BySignature(IEnumerable<PublicMember> members) => members
        .GroupBy(static m => (m.Type, m.Signature))
        .ToDictionary(static g => g.Key, static g => g.First());

    private static string Section(string title, IEnumerable<string> lines)
    {
        string body = string.Join('\n', lines);
        return $"\n## {title}\n\n{(body.Length > 0 ? body : "None.")}\n";
    }

    // A removed type is one line unless its members name different replacements. The type that held the v2 methods names one
    // for each, too many to list, so its line says how to ask for one.
    private static IEnumerable<string> Removed(IEnumerable<PublicMember> gone, IReadOnlyDictionary<string, PublicType> remainingTypes) => gone
        .GroupBy(static m => m.Type, StringComparer.Ordinal)
        .SelectMany(type => {
            string[] names = [.. type.Select(static m => m.Name).Distinct(StringComparer.Ordinal)];
            int messages = type.Select(static m => m.Obsolete).Distinct(StringComparer.Ordinal).Count();

            return remainingTypes.ContainsKey(type.Key) || (messages > 1 && names.Length <= MaxListedMembers)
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
    internal static string? ReadOnly(string signature) =>
        Setter().Match(signature) is { Success: true } setter ? signature[..setter.Index] + "}" : null;

    [GeneratedRegex("(?:protected )?(?:init|set); }$")]
    private static partial Regex Setter();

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
