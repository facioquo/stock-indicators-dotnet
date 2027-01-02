using System.Globalization;
using System.Reflection;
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

    /// <summary>The version's catalog, one line per indicator.</summary>
    /// <param name="query">Keeps only ids, names, or categories that contain it; <see langword="null"/> keeps all.</param>
    public string ListIndicators(string? query = null)
    {
        IEnumerable<IGrouping<string, CatalogListing>> indicators = Matching(query);

        StringBuilder text = new();

        foreach (IGrouping<string, CatalogListing> indicator in indicators)
        {
            CatalogListing first = indicator.First();
            text.Append(CultureInfo.InvariantCulture, $"- {indicator.Key}: {first.Name} ({first.Category}; {string.Join(", ", indicator.Select(static l => $"{l.Style} `{l.MethodName}`"))})\n");
        }

        // A purpose such as "volatility" matches few names, so a filtered list must not read as every indicator that serves it.
        string scope = query is null
            ? string.Empty
            : "The query matches ids, names, and categories only. To choose by purpose, call find_indicators without it.\n\n";

        return text.Length == 0
            ? $"{ResolvedVersionFinder.PackageId} {Version}'s catalog lists no indicator matching \"{query}\". {scope}Source: {AssemblySource}"
            : $"{text}\n{scope}Source: {AssemblySource}";
    }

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
    /// <param name="cancellationToken">Cancels reading the documentation pages.</param>
    public async Task<IndicatorGuidance> DescribeAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        List<CatalogListing> listings = [.. _catalog.Where(l => l.Id.Equals(id, StringComparison.OrdinalIgnoreCase))];

        if (listings.Count == 0)
        {
            return new IndicatorGuidance(id, Version, [
                new GuidanceSection("Indicator", null, $"{AssemblySource}, which has no indicator with id {id}"),
            ]);
        }

        CatalogListing primary = listings.Find(l => l.Style == "Series") ?? listings[0];
        List<(CatalogListing Listing, MethodInfo Method)> methods = [.. listings.SelectMany(l => Methods(l).Select(m => (l, m)))];
        Type? declaringType = methods.Select(m => m.Method.DeclaringType).FirstOrDefault(t => t is not null);
        (string? page, VersionedFile pageFile) = await IndicatorPageAsync(primary, declaringType, cancellationToken).ConfigureAwait(false);
        string pageSource = PageSource(page ?? $"docs/indicators/{PageSlugs(primary, declaringType).First()}.md");

        return new IndicatorGuidance(primary.Id, Version, [
            new GuidanceSection("Indicator", $"{primary.Name}, category {primary.Category}, in the {string.Join(", ", listings.Select(l => l.Style))} styles.", AssemblySource),
            new GuidanceSection("Methods", MethodsText(methods), $"{AssemblySource} and {DocsSource}"),
            new GuidanceSection("Parameters", ParametersText(primary, methods.Find(m => m.Listing == primary).Method), $"{AssemblySource} and {DocsSource}"),
            new GuidanceSection("Validation", ValidationText(methods, declaringType), DocsSource),
            new GuidanceSection("Results", ResultsText(primary), $"{AssemblySource} and {DocsSource}"),
            PageSection("Warmup and convergence", pageFile, pageSource, text => WarmupText(text)
                ?? "The page has no \"Historical price bars requirements\" section and no convergence note."),
            PageSection("Examples", pageFile, pageSource, text => Join(DocsPage.CSharpBlocks(text)) ?? "The page has no C# code blocks."),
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
