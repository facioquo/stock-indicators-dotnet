using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>
/// Answers questions about one restored library version from that version's own content: the
/// catalog and XML documentation in its package, and the documentation pages at the commit the
/// package was built from. A part the version lacks is reported missing, never taken from another version.
/// </summary>
internal sealed partial class LibraryGuidance : IDisposable
{
    private const string Namespace = "FacioQuo.Stock.Indicators";

    private readonly AssemblyLoadContext _context;
    private readonly Assembly _assembly;
    private readonly XmlDocs? _docs;
    private readonly IVersionedContent _content;
    private readonly List<CatalogListing> _catalog;
    private readonly Dictionary<string, Task<VersionedFile>> _files = new(StringComparer.Ordinal);

    private LibraryGuidance(LibraryPackage package, string framework, AssemblyLoadContext context, Assembly assembly, IVersionedContent content)
    {
        Package = package;
        Framework = framework;
        _context = context;
        _assembly = assembly;
        _content = content;
        _docs = XmlDocs.Load(Path.ChangeExtension(assembly.Location, ".xml"));
        _catalog = CatalogListing.Parse(CatalogJson(assembly));
    }

    /// <summary>The package this guidance describes.</summary>
    public LibraryPackage Package { get; }

    /// <summary>The shipped target framework whose assembly and XML docs were read.</summary>
    public string Framework { get; }

    private string Version => Package.Version;

    private string AssemblySource => $"{ResolvedVersionFinder.PackageId} {Version} catalog (lib/{Framework}/{LibraryPackage.AssemblyName}.dll)";

    private string DocsSource => _docs is null
        ? $"{ResolvedVersionFinder.PackageId} {Version} XML docs (none shipped in lib/{Framework}/)"
        : $"{ResolvedVersionFinder.PackageId} {Version} XML docs (lib/{Framework}/{LibraryPackage.AssemblyName}.xml)";

    /// <summary>Loads the version a project resolves, reading the assembly for its target framework where this runtime can.</summary>
    /// <param name="target">One target framework's resolution from <see cref="ResolvedVersionFinder"/>.</param>
    /// <param name="content">Where versioned documentation pages are read from.</param>
    /// <exception cref="InvalidOperationException">The package is not on disk, sits inside the workspace, or its folder holds another version.</exception>
    public static LibraryGuidance Load(TargetResolution target, IVersionedContent content)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (target.RefusedPackageFolder is { } refused)
        {
            throw new InvalidOperationException($"'{refused}' is inside this workspace, so the server won't load code from it. Restore {ResolvedVersionFinder.PackageId} into NuGet's global packages folder (NUGET_PACKAGES, or .nuget/packages in your home folder).");
        }

        if (target.PackageFolder is not { } folder)
        {
            throw new InvalidOperationException($"{ResolvedVersionFinder.PackageId} {target.Version} is not in any packages folder the restore lists: run `dotnet restore` again.");
        }

        LibraryPackage package = LibraryPackage.Open(folder);

        // The folder comes from the project's own restore output, so it must hold the version that restore resolved.
        return LibraryPackage.SameVersion(package.Version, target.Version)
            ? Load(package, content, target.TargetFramework)
            : throw new InvalidOperationException($"'{folder}' holds {ResolvedVersionFinder.PackageId} {package.Version}, not the resolved {target.Version}: run `dotnet restore` again.");
    }

    /// <summary>Loads <paramref name="package"/> into its own collectible load context.</summary>
    /// <param name="package">The restored package.</param>
    /// <param name="content">Where versioned documentation pages are read from.</param>
    /// <param name="targetFramework">The consuming project's target framework, used when the package ships it and this runtime can load it.</param>
    /// <exception cref="NotSupportedException">The package ships no assembly this runtime can load.</exception>
    public static LibraryGuidance Load(LibraryPackage package, IVersionedContent content, string? targetFramework = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(content);

        string framework = package.LoadableFramework(targetFramework)
            ?? throw new NotSupportedException($"{ResolvedVersionFinder.PackageId} {package.Version} ships {string.Join(", ", package.TargetFrameworks)}, and this runtime ({Environment.Version}) can load none of them.");

        AssemblyLoadContext context = new($"{ResolvedVersionFinder.PackageId} {package.Version}", isCollectible: true);

        try
        {
            Assembly assembly = context.LoadFromAssemblyPath(Path.Combine(package.Folder, "lib", framework, $"{LibraryPackage.AssemblyName}.dll"));
            return new LibraryGuidance(package, framework, context, assembly, content);
        }
        catch
        {
            context.Unload();
            throw;
        }
    }

    /// <summary>What the version ships: its target frameworks, source commit, and catalog size.</summary>
    public string Overview =>
        $"{ResolvedVersionFinder.PackageId} {Version} ships libraries for {string.Join(", ", Package.TargetFrameworks)}"
        + $" and lists {_catalog.Select(static l => l.Id).Distinct(StringComparer.Ordinal).Count()} indicators in its catalog."
        + (Package.RepositoryCommit is null
            ? " Its .nuspec names no source commit, so its documentation pages are missing."
            : $" It was built from {Package.SourceName}; its documentation pages are {PagesOrigin(Package.RepositoryCommit)}.")
        + $"\n\nSource: {Package.Folder}";

    /// <summary>The indicator ids this version's catalog lists.</summary>
    public IReadOnlyList<string> IndicatorIds => [.. _catalog.Select(static l => l.Id).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>Each catalog indicator's id and name.</summary>
    internal IReadOnlyDictionary<string, string> IndicatorNames => _catalog
        .GroupBy(static l => l.Id, StringComparer.Ordinal)
        .OrderBy(static g => g.Key, StringComparer.Ordinal)
        .ToDictionary(static g => g.Key, static g => g.First().Name, StringComparer.Ordinal);

    /// <summary>Whether <paramref name="text"/> is part of an indicator's id, name, or the methods and types its code uses.</summary>
    /// <param name="id">The indicator's catalog id.</param>
    /// <param name="text">What to look for, in any case.</param>
    internal bool IndicatorMatches(string id, string text) => _catalog
        .Any(l => l.Id == id && new[] { l.Id, l.Name, l.MethodName, l.ResultType ?? string.Empty }
            .Concat(Methods(l).SelectMany(static m => new[] { m.DeclaringType?.Name ?? string.Empty, m.ReturnType.Name }))
            .Any(name => name.Contains(text, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The default and range the catalog lists for each indicator's parameters.</summary>
    internal Dictionary<(string Id, string Parameter), string> CatalogRanges => _catalog
        .GroupBy(static l => l.Id, StringComparer.Ordinal)
        .SelectMany(static g => Primary([.. g]).Parameters.Select(p => (Key: (g.Key, p.Name), Parameter: p)))
        .ToDictionary(
            static p => p.Key,
            static p => $"default {p.Parameter.Default ?? "none"}, range {p.Parameter.Minimum ?? "any"} to {p.Parameter.Maximum ?? "any"}");

    /// <summary>
    /// What a consumer's code can use: the public types, what they declare, and the protected members a class derived from
    /// them can use. What the compiler adds is left out.
    /// </summary>
    internal PublicCode PublicCode => new(
        [.. ExportedTypes.SelectMany(static t => Accessible(t)
            .Select(m => Member(t, m.Member, m.Signature))
            .OrderBy(static m => m.Signature, StringComparer.Ordinal))],
        // Types that differ only in their type parameters count as one.
        ExportedTypes.GroupBy(Name, StringComparer.Ordinal).ToDictionary(static g => g.Key, static g => Describe([.. g]), StringComparer.Ordinal));

    /// <summary>Describes the types that share a name.</summary>
    /// <param name="types">The types, the one with the fewest type parameters first.</param>
    internal static PublicType Describe(Type[] types) => new(
        CSharpSignature.Kind(types[0]),
        ObsoleteOn(types[0])?.Message,
        [.. types.SelectMany(static t => BaseTypes(t).Concat(t.GetInterfaces())).Where(static t => t.IsVisible).Select(CSharpSignature.TypeName)],
        // A class doesn't inherit an interface's members, but an interface does.
        [.. types.SelectMany(static t => t.IsInterface ? t.GetInterfaces() : BaseTypes(t)).SelectMany(Accessible).Select(static m => m.Signature)],
        // An override hides the abstract member it supplies.
        [.. types.SelectMany(static t => t.IsInterface
                ? t.GetInterfaces().SelectMany(static i => i.GetMembers())
                : t.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Where(m => m.DeclaringType != t))
            .Where(static m => CSharpSignature.Modifiers(m) is var modifiers
                && (modifiers.Contains("abstract", StringComparison.Ordinal) || modifiers.Contains("required", StringComparison.Ordinal)))
            .Select(static m => (Base: m.DeclaringType is { } declaring ? CSharpSignature.TypeName(declaring) : string.Empty, Signature: CSharpSignature.WriteAccessible(m) ?? string.Empty))
            .Where(static m => m.Signature.Length > 0)]);

    // A JSON serializer context declares one generated property per type.
    private IEnumerable<Type> ExportedTypes => _assembly.GetExportedTypes()
        .Where(static t => t.Namespace == Namespace && t.BaseType?.Name != "JsonSerializerContext")
        .OrderBy(static t => t.FullName, StringComparer.Ordinal);

    private static string Name(Type type) => type.Name.Split('`')[0];

    private static IEnumerable<Type> BaseTypes(Type type)
    {
        for (Type? current = type.BaseType; current is not null && current != typeof(object) && current != typeof(ValueType); current = current.BaseType)
        {
            yield return current;
        }
    }

    // What a type declares that a consumer's code can name. EqualityContract is the one member a record adds without
    // marking it generated.
    private static IEnumerable<(MemberInfo Member, string Signature)> Accessible(Type type) => type
        .GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(static m => !m.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) && m.Name != "EqualityContract")
        .Select(static m => (Member: m, Signature: CSharpSignature.WriteAccessible(m) ?? string.Empty))
        .Where(static m => m.Signature.Length > 0);

    private static PublicMember Member(Type type, MemberInfo member, string signature)
    {
        ObsoleteAttribute? obsolete = ObsoleteOn(member) ?? ObsoleteOn(type);

        return new PublicMember(
            Name(type),
            member is ConstructorInfo ? "new" : member.Name,
            signature,
            CSharpSignature.Modifiers(member),
            obsolete is null ? null : obsolete.Message ?? string.Empty,
            obsolete is { IsError: true });
    }

    /// <summary>
    /// The library's own <c>[Obsolete]</c>. The compiler adds one for older compilers, such as to the constructors of a type
    /// with required members, which only its message tells apart.
    /// </summary>
    /// <param name="member">The type or member.</param>
    internal static ObsoleteAttribute? ObsoleteOn(MemberInfo member) =>
        member.GetCustomAttribute<ObsoleteAttribute>(inherit: false) is { } obsolete
        && !(member.IsDefined(typeof(CompilerFeatureRequiredAttribute), inherit: false)
            && obsolete.Message?.EndsWith("not supported in this version of your compiler.", StringComparison.Ordinal) == true)
            ? obsolete
            : null;

    /// <summary>The version's catalog, one line per indicator.</summary>
    /// <param name="query">
    /// Keeps only the indicators that best match its words, in their id, name, category, or page description, and adds the
    /// description to each; <see langword="null"/> lists all without descriptions.
    /// </param>
    /// <param name="cancellationToken">Cancels reading the documentation pages.</param>
    public async Task<string> ListIndicatorsAsync(string? query = null, CancellationToken cancellationToken = default)
    {
        List<IGrouping<string, CatalogListing>> indicators = [.. _catalog
            .GroupBy(static l => l.Id, StringComparer.Ordinal)
            .OrderBy(static g => g.Key, StringComparer.Ordinal)];

        if (query is null)
        {
            return $"{string.Concat(indicators.Select(static i => Line(i, null)))}\nSource: {AssemblySource}";
        }

        HashSet<string> named = [.. FindIds(query)];
        string[] words = [.. Word().Matches(query).Select(static m => m.Value).Where(static w => !FillerWords.Contains(w)).Distinct(StringComparer.OrdinalIgnoreCase)];
        List<(IGrouping<string, CatalogListing> Indicator, string? Description, string[] Matched)> found = [];
        int unread = 0;

        foreach (IGrouping<string, CatalogListing> indicator in indicators)
        {
            (string? description, bool readable) = await DescriptionAsync([.. indicator], cancellationToken).ConfigureAwait(false);
            CatalogListing first = indicator.First();
            string text = $"{first.Id} {first.Name} {CategoryWords(first.Category)} {description}";
            found.Add((indicator, description, [.. words.Where(w => StartsAWord(text, w))]));
            unread += readable ? 0 : 1;
        }

        // A word few indicators share says more about the purpose than one that most do, such as "price".
        Dictionary<string, double> weights = words.ToDictionary(
            static w => w,
            w => Math.Log((found.Count + 1.0) / (found.Count(f => f.Matched.Contains(w)) + 0.5)));
        List<(IGrouping<string, CatalogListing> Indicator, string? Description, double Score, bool Full)> scored = [.. found.Select(f => (
            f.Indicator,
            f.Description,
            named.Contains(f.Indicator.Key) ? double.PositiveInfinity : f.Matched.Sum(w => weights[w]),
            named.Contains(f.Indicator.Key) || (words.Length > 0 && f.Matched.Length == words.Length)))];

        // Beside an indicator the query names, only full matches belong; otherwise those close to the best match do.
        double closest = named.Count > 0 ? double.PositiveInfinity : scored.Max(static s => s.Score) * CloseMatch;
        List<(IGrouping<string, CatalogListing> Indicator, string? Description, double Score, bool Full)> kept =
            [.. scored.Where(s => s.Full || (s.Score > 0 && s.Score >= closest)).OrderByDescending(static s => s.Full).ThenByDescending(static s => s.Score)];

        bool described = scored.Exists(static s => s.Description is not null);
        string searched = described
            ? "Matches follow the wording of each indicator's page, so others can serve the same purpose. To weigh them all, call find_indicators without a query.\n\n"
                + (unread == 0 ? string.Empty : $"The search was partial: the pages of {unread} of the indicators could not be read, so only their ids, names, and categories were searched.\n\n")
            : "Only ids, names, and categories were searched, because this version's pages, which say what each indicator measures, "
                + $"are {(Package.RepositoryCommit is { } commit ? PagesOrigin(commit) : "missing")}. To choose by purpose, call find_indicators without a query.\n\n";
        string source = described ? $"{AssemblySource} and {PageSource("docs/indicators/")}" : AssemblySource;

        return kept.Count == 0
            ? $"{ResolvedVersionFinder.PackageId} {Version}'s catalog lists no indicator matching \"{query}\". Try one word for what it measures, such as \"momentum\", or omit the query to list all.\n\n{searched}Source: {source}"
            : (!kept.Exists(static k => k.Full) ? "No indicator matches every word; these are the closest.\n\n" : string.Empty)
                + $"{string.Concat(kept.Select(static k => Line(k.Indicator, k.Description)))}\n{searched}Source: {source}";
    }

    private static string Line(IGrouping<string, CatalogListing> indicator, string? description)
    {
        CatalogListing first = indicator.First();
        return $"- {indicator.Key}: {first.Name} ({first.Category}; {string.Join(", ", indicator.Select(static l => $"{l.Style} `{l.MethodName}`"))})"
            + (description is null ? "\n" : $". {description}\n");
    }

    private async Task<(string? Text, bool Readable)> DescriptionAsync(IReadOnlyList<CatalogListing> listings, CancellationToken cancellationToken)
    {
        CatalogListing primary = Primary(listings);
        Type? declaringType = Methods(primary).Select(static m => m.DeclaringType).FirstOrDefault();
        (_, VersionedFile page) = await IndicatorPageAsync(primary, declaringType, cancellationToken).ConfigureAwait(false);
        return (page.Text is { } text ? DocsPage.Description(text) : null, page.State != ContentState.Unreadable);
    }

    private static CatalogListing Primary(IReadOnlyList<CatalogListing> listings) =>
        listings.FirstOrDefault(static l => l.Style == nameof(IndicatorStyle.Series)) ?? listings[0];

    // "trend" and "trends" both find "trending", and "rsi" doesn't find "reversion".
    private static bool StartsAWord(string text, string word) =>
        Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(Singular(word))}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    // The part a plural shares with its singular, which is enough to match the start of either.
    private static string Singular(string word) =>
        word.Length <= 3 || word.EndsWith("ss", StringComparison.OrdinalIgnoreCase) ? word
        : PluralEnding().Replace(word, string.Empty);

    // PriceTrend is two words to someone searching.
    private static string CategoryWords(string category) => WordStart().Replace(category, " ");

    private static readonly HashSet<string> FillerWords = new(
        [
            "a", "an", "and", "are", "can", "detect", "do", "does", "find", "for", "how", "i", "in", "indicator", "indicators", "is", "it", "me",
            "measure", "measures", "my", "of", "on", "or", "show", "shows", "that", "the", "this", "to", "what", "when", "which", "with",
        ],
        StringComparer.OrdinalIgnoreCase);

    // The share of the best match's score that still counts as close.
    private const double CloseMatch = 0.6;

    [GeneratedRegex("ies$|(?<=ss|x|ch|sh)es$|s$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PluralEnding();

    [GeneratedRegex(@"[\p{L}\p{N}%]+")]
    private static partial Regex Word();

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordStart();

    /// <summary>The ids of the indicators that a catalog id, or a method or type name from code, names.</summary>
    /// <param name="name">Such as <c>RSI</c>, <c>ToRsi</c>, <c>RsiHub</c>, or <c>RsiResult</c>, ignoring case.</param>
    /// <returns>One id, none, or several when indicators share the method, as PLUS and PLUS-SERIES do.</returns>
    public IReadOnlyList<string> IdsFor(string name)
    {
        if (IndicatorIds.FirstOrDefault(id => id.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } exact)
        {
            return [exact];
        }

        return [.. _catalog
            .Where(l => BareName(l.MethodName).Equals(BareName(name), StringComparison.OrdinalIgnoreCase)
                || name.Equals(l.ResultType, StringComparison.OrdinalIgnoreCase))
            .Select(static l => l.Id)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>The ids of indicators whose id, name, or category contains <paramref name="query"/>.</summary>
    /// <param name="query">The text to look for, ignoring case.</param>
    public IReadOnlyList<string> FindIds(string query) => [.. Matching(query).Select(static g => g.Key)];

    /// <summary>Everything this version says about one indicator.</summary>
    /// <param name="id">The catalog id, such as <c>RSI</c>.</param>
    /// <param name="style">Narrows methods, notes, and examples to one style; <see langword="null"/> covers all.</param>
    /// <param name="cancellationToken">Cancels reading the documentation pages.</param>
    public async Task<IndicatorGuidance> DescribeAsync(string id, IndicatorStyle? style = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        List<CatalogListing> listings = [.. _catalog.Where(l => l.Id.Equals(id, StringComparison.OrdinalIgnoreCase))];

        if (listings.Count == 0)
        {
            return new IndicatorGuidance(id, Version, [
                new GuidanceSection("Indicator", null, $"{AssemblySource}, which has no indicator with id {id}"),
            ]);
        }

        CatalogListing primary = Primary(listings);
        List<(CatalogListing Listing, MethodInfo Method)> methods = [.. listings.SelectMany(l => Methods(l).Select(m => (l, m)))];
        Type? declaringType = methods.Select(m => m.Method.DeclaringType).FirstOrDefault(t => t is not null);
        List<(CatalogListing Listing, MethodInfo Method)> shown = [.. methods.Where(m => style is null || m.Listing.Style == style.ToString())];
        (string? page, VersionedFile pageFile) = await IndicatorPageAsync(primary, declaringType, cancellationToken).ConfigureAwait(false);
        string pageSource = PageSource(page ?? $"docs/indicators/{PageSlugs(primary, declaringType).First()}.md");

        return new IndicatorGuidance(primary.Id, Version, [
            new GuidanceSection("Indicator", $"{primary.Name}, category {primary.Category}, in the {string.Join(", ", listings.Select(l => l.Style))} styles.", AssemblySource),
            PageSection("What it measures", pageFile, pageSource, text => DocsPage.Description(text) ?? "The page has no description."),
            new GuidanceSection("Methods", MethodsText(shown) ?? (style is null ? null : $"This indicator has no {style} style in this version."), $"{AssemblySource} and {DocsSource}"),
            new GuidanceSection("Parameters", ParametersText(primary, methods.Find(m => m.Listing == primary).Method), $"{AssemblySource} and {DocsSource}"),
            new GuidanceSection("Validation", ValidationText(shown.Count > 0 ? shown : methods, declaringType), DocsSource),
            new GuidanceSection("Results", ResultsText(primary), $"{AssemblySource} and {DocsSource}"),
            PageSection("Warmup and convergence", pageFile, pageSource, text => WarmupText(text)
                ?? "The page has no \"Historical price bars requirements\" section and no convergence note."),
            PageSection("Behavior and limits", pageFile, pageSource, text => BehaviorText(text, style) ?? "The page has no notes on its results or chaining."),
            PageSection("Examples", pageFile, pageSource, text => ExamplesText(text, style) ?? (style is null ? "The page has no C# examples." : $"The page has no C# examples for the {style} style.")),
            await MigrationSectionAsync(primary, declaringType, pageFile.State == ContentState.Found ? page : null, cancellationToken).ConfigureAwait(false),
        ]);
    }

    /// <inheritdoc/>
    public void Dispose() => _context.Unload();

    private IEnumerable<IGrouping<string, CatalogListing>> Matching(string? query) =>
        _catalog
            .GroupBy(l => l.Id, StringComparer.Ordinal)
            .Where(g => query is null
                || g.Key.Contains(query, StringComparison.OrdinalIgnoreCase)
                || g.First().Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || g.First().Category.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(g => g.Key, StringComparer.Ordinal);

    // ToRsi, v2's GetRsi, ToRsiHub, RsiHub, and RsiList all name Rsi.
    private static string BareName(string name) => Affixes().Replace(name, string.Empty);

    [GeneratedRegex("^(?:To|Get)(?=[A-Z])|(?:Hub|List)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Affixes();

    // The library serializes its own catalog, so the shape read here is the shape that version ships.
    // Its ToJson uses reflection-based JSON, so the host must not turn that off.
    private static string CatalogJson(Assembly assembly)
    {
        Type catalog = assembly.GetType($"{Namespace}.Catalog")
            ?? throw new NotSupportedException($"{assembly.GetName().Version} has no {Namespace}.Catalog type.");

        object? listings = catalog.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes)?.Invoke(null, null);
        MethodInfo? toJson = catalog.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(static m => m.Name == "ToJson" && m.GetParameters().Length == 2);

        return listings is not null && toJson?.Invoke(null, [listings, null]) is string json
            ? json
            : throw new NotSupportedException($"{assembly.GetName().Version} has no Catalog.Get() and Catalog.ToJson(listings, filePath).");
    }

    // Shared method names (IndyMath's Plus serves PLUS and PLUS-SERIES) are told apart by the listing's
    // parameter names, and Series from Stream by whether the first parameter is a list.
    private IEnumerable<MethodInfo> Methods(CatalogListing listing) =>
        _assembly.GetExportedTypes()
            .Where(t => !t.IsNested && t.Namespace == Namespace)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => m.Name == listing.MethodName && Serves(m, listing))
            .OrderBy(m => m.GetParameters().Length);

    private static bool Serves(MethodInfo method, CatalogListing listing)
    {
        ParameterInfo[] parameters = method.GetParameters();
        bool list = IsList(parameters.FirstOrDefault()?.ParameterType);

        return listing.Parameters.All(p => parameters.Any(mp => mp.Name == p.Name))
            && listing.Style switch {
                "Series" => list,
                "Stream" => !list,
                _ => true,
            };
    }

    private static bool IsList(Type? type) =>
        type is { IsGenericType: true } && type.Name.StartsWith("IReadOnlyList", StringComparison.Ordinal);

    private string? MethodsText(List<(CatalogListing Listing, MethodInfo Method)> methods)
    {
        if (methods.Count == 0)
        {
            return null;
        }

        StringBuilder text = new();

        foreach ((CatalogListing listing, MethodInfo method) in methods)
        {
            text.Append(CultureInfo.InvariantCulture, $"- {listing.Style}: `{CSharpSignature.Write(method)}`");

            if (XmlDocs.Text(_docs?.For(method)?.Element("summary")) is { Length: > 0 } summary)
            {
                text.Append(CultureInfo.InvariantCulture, $"\n  {summary}");
            }

            text.Append('\n');
        }

        return text.ToString().TrimEnd();
    }

    private string? ParametersText(CatalogListing listing, MethodInfo? method)
    {
        if (listing.Parameters.Count == 0)
        {
            return "The catalog lists no parameters.";
        }

        XElement? docs = method is null ? null : _docs?.For(method);

        return string.Join('\n', listing.Parameters.Select(p => ParameterLine(p, docs)));
    }

    private static string ParameterLine(CatalogParameter parameter, XElement? docs)
    {
        string? defaultName = parameter.Options.FirstOrDefault(o => o.StartsWith($"{parameter.Default} = ", StringComparison.Ordinal));
        string description = XmlDocs.Text(docs?.Elements("param").FirstOrDefault(p => (string?)p.Attribute("name") == parameter.Name));

        return $"- `{parameter.Name}` ({parameter.DataType}{(parameter.IsRequired ? ", required" : string.Empty)})"
            + (parameter.Default is null ? string.Empty : $", default {parameter.Default}")
            + (defaultName is null ? string.Empty : $" ({defaultName[(defaultName.IndexOf('=', StringComparison.Ordinal) + 2)..]})")
            + (parameter.Minimum is null && parameter.Maximum is null ? string.Empty : $", range {parameter.Minimum ?? "any"} to {parameter.Maximum ?? "any"}")
            + (parameter.Options.Count == 0 ? string.Empty : $", options {string.Join(", ", parameter.Options)}")
            + (description.Length > 0 ? $": {description}" : string.Empty);
    }

    // The thrown exceptions the factory methods and the indicator's Validate method document.
    private string? ValidationText(List<(CatalogListing Listing, MethodInfo Method)> methods, Type? declaringType)
    {
        IEnumerable<XElement> entries = methods.Select(m => _docs?.For(m.Method)).OfType<XElement>()
            .Concat(declaringType?.FullName is { } type ? ValidateEntries(type, methods) : []);

        List<string> rules = [.. entries
            .SelectMany(e => e.Elements("exception"))
            .Select(e => $"- `{XmlDocs.CrefName((string?)e.Attribute("cref") ?? string.Empty)}`: {XmlDocs.Text(e)}")
            .Distinct(StringComparer.Ordinal)];

        return rules.Count == 0 ? null : string.Join('\n', rules);
    }

    // A type shared by several listings (IndyMath) has a Validate overload per parameter set; keep the ones for these parameters.
    private IEnumerable<XElement> ValidateEntries(string type, List<(CatalogListing Listing, MethodInfo Method)> methods)
    {
        HashSet<string> parameters = [.. methods.SelectMany(m => m.Method.GetParameters()).Select(p => p.Name ?? string.Empty)];

        return (_docs?.ForMethods(type, "Validate") ?? [])
            .Where(v => v.Elements("param").All(p => parameters.Contains((string?)p.Attribute("name") ?? string.Empty)));
    }

    private string? ResultsText(CatalogListing listing)
    {
        if (listing.Results.Count == 0)
        {
            return null;
        }

        StringBuilder text = new(listing.ResultType is null ? string.Empty : $"Rows are `{listing.ResultType}`.\n");

        foreach (CatalogResult result in listing.Results)
        {
            string summary = XmlDocs.Text(_docs?.ForMember($"P:{Namespace}.{listing.ResultType}.{result.DataName}")?.Element("summary"));
            text.Append(CultureInfo.InvariantCulture, $"- `{result.DataName}` ({result.DisplayName}){(summary.Length > 0 ? $": {summary}" : string.Empty)}\n");
        }

        return text.ToString().TrimEnd();
    }

    private static string? WarmupText(string page) =>
        Join([.. new[] { DocsPage.Section(page, "Historical price bars requirements") }.OfType<string>(), .. DocsPage.Containers(page, "convergence")]);

    // What the page says about each style's results and chaining, and why a style is missing. Warmup has its own section.
    private static string? BehaviorText(string page, IndicatorStyle? style) =>
        ByStyle(DocsPage.StyledBlocks(page).Where(static b => !b.IsCode
            && (b.Style is not null || b.Note is not null || b.Section is "Response" or "Chaining")
            && b.Note?.Contains("convergence", StringComparison.OrdinalIgnoreCase) != true
            && b.Section != "Utilities"), style);

    // Each style's Response snippet only names the result type, which the methods already do. Code beside them is a real example.
    private static string? ExamplesText(string page, IndicatorStyle? style) =>
        ByStyle(DocsPage.StyledBlocks(page).Where(static b => b.IsCode && (b.Section != "Response" || (b.Style is null && b.Text.Contains(';', StringComparison.Ordinal)))), style);

    private static string? ByStyle(IEnumerable<PageBlock> blocks, IndicatorStyle? style) =>
        Join([.. blocks
            .Where(b => style is null || b.Style is null || b.Style == style)
            .GroupBy(static b => b.Style)
            .OrderBy(static g => g.Key is null ? -1 : (int)g.Key)
            .Select(static g => (g.Key is null ? string.Empty : $"### {g.Key}\n\n")
                + string.Join("\n\n", g.Select(static b => b.Note is null ? b.Text : $"{b.Note}:{(b.IsCode || b.Text.StartsWith("- ", StringComparison.Ordinal) ? "\n\n" : " ")}{b.Text}").Distinct(StringComparer.Ordinal)))]);

    private async Task<GuidanceSection> MigrationSectionAsync(CatalogListing listing, Type? declaringType, string? page, CancellationToken cancellationToken)
    {
        // The guide for a major version is docs/migration/v{major}.md, read at this version's commit.
        string path = $"docs/migration/v{Version.Split('.')[0]}.md";
        VersionedFile guide = await FileAsync(path, cancellationToken).ConfigureAwait(false);

        if (guide.Text is null)
        {
            return new GuidanceSection("Migration notes", null, PageSource(path), guide.State == ContentState.Unreadable);
        }

        List<string> terms = [listing.Id, listing.MethodName];

        if (declaringType is not null)
        {
            terms.Add(declaringType.Name);
        }

        if (page is not null)
        {
            terms.Add($"/indicators/{Path.GetFileNameWithoutExtension(page)}");
        }

        IReadOnlyList<string> mentions = DocsPage.Mentions(guide.Text, terms);

        return new GuidanceSection(
            "Migration notes",
            mentions.Count > 0
                ? Join(mentions)
                : $"No paragraph of the v{Version.Split('.')[0]} migration guide names any of {string.Join(", ", terms.Select(static t => $"`{t}`"))}.",
            PageSource(path));
    }

    // The page is the method name, or else the declaring type, in kebab case: ToStdDevChannels -> std-dev-channels.
    // The path is the candidate that was read or could not be read, or null when every candidate is absent.
    private async Task<(string? Path, VersionedFile File)> IndicatorPageAsync(CatalogListing listing, Type? declaringType, CancellationToken cancellationToken)
    {
        foreach (string slug in PageSlugs(listing, declaringType))
        {
            string path = $"docs/indicators/{slug}.md";
            VersionedFile file = await FileAsync(path, cancellationToken).ConfigureAwait(false);

            // A later candidate is never shown in place of one that could not be read.
            if (file.State != ContentState.Absent)
            {
                return (path, file);
            }
        }

        return (null, VersionedFile.Absent);
    }

    private static GuidanceSection PageSection(string title, VersionedFile page, string source, Func<string, string> read) =>
        new(title, page.Text is { } text ? read(text) : null, source, page.State == ContentState.Unreadable);

    private static IEnumerable<string> PageSlugs(CatalogListing listing, Type? declaringType)
    {
        string method = listing.MethodName.StartsWith("To", StringComparison.Ordinal) ? listing.MethodName[2..] : listing.MethodName;
        return new[] { method, declaringType?.Name }.OfType<string>().Select(Kebab).Distinct(StringComparer.Ordinal);
    }

    private static string Kebab(string name)
    {
        StringBuilder slug = new(name.Length + 4);

        for (int i = 0; i < name.Length; i++)
        {
            bool upper = char.IsUpper(name[i]);
            bool wordStart = i > 0 && upper
                && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1])));

            slug.Append(wordStart ? "-" : string.Empty).Append(char.ToLowerInvariant(name[i]));
        }

        return slug.ToString();
    }

    // Found and absent files are remembered; an unreadable or failed read is forgotten so the next ask retries it.
    // The shared read runs without any one caller's token, and each caller stops waiting on its own.
    private async Task<VersionedFile> FileAsync(string path, CancellationToken cancellationToken)
    {
        if (Package.Repository is not { } url || Package.RepositoryCommit is not { } commit)
        {
            return VersionedFile.Absent;
        }

        Task<VersionedFile>? read;

        lock (_files)
        {
            if (!_files.TryGetValue(path, out read) || Stale(read))
            {
                _files[path] = read = _content.GetAsync(url, commit, path, CancellationToken.None);
            }
        }

        VersionedFile? file = null;

        try
        {
            file = await read.WaitAsync(cancellationToken).ConfigureAwait(false);
            return file;
        }
        finally
        {
            if (read.IsFaulted || read.IsCanceled || file?.State == ContentState.Unreadable)
            {
                lock (_files)
                {
                    if (_files.TryGetValue(path, out Task<VersionedFile>? cached) && cached == read)
                    {
                        _files.Remove(path);
                    }
                }
            }
        }
    }

    // A finished read that failed or came back unreadable is retried, even when no caller saw it finish.
    private static bool Stale(Task<VersionedFile> read) =>
        read.IsFaulted || read.IsCanceled || (read.IsCompletedSuccessfully && read.Result.State == ContentState.Unreadable);

    private string PageSource(string path) => Package.RepositoryCommit is null
        ? $"{path} (the {Version} package names no source commit)"
        : $"{path} at {Package.SourceName}, the commit {ResolvedVersionFinder.PackageId} {Version} was built from, {PagesOrigin(Package.RepositoryCommit)}";

    private string PagesOrigin(string commit) => Package.Repository is { } repository
        ? _content.Origin(repository, commit)
        : "missing, because its .nuspec names no repository";

    private static string? Join(IReadOnlyCollection<string> parts) => parts.Count == 0 ? null : string.Join("\n\n", parts);
}
