using System.Reflection;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

/// <summary>Loads the two real library versions the test project downloads, once for every test.</summary>
public sealed class TwoVersions : IDisposable
{
    internal const string OldCommit = "80a1e9813da711e8f2e9e918c362060a78ab3102";
    internal const string NewCommit = "246bedbc24977e8de8d997e287791cd1403a438a";

    internal const string Page = """
        # Relative Strength Index (RSI)

        ```csharp
        // C# usage syntax
        IReadOnlyList<RsiResult> results =
          bars.ToRsi(lookbackPeriods);
        ```

        ### Historical price bars requirements

        You must have at least `N+100` periods of `bars`.

        ## Response

        ::: warning 🚩 ⚞ Convergence warning
        The first `10×N` periods will have decreasing magnitude.
        :::
        """;

    internal const string Guide = """
        # Migration from v2 to v3

        ### Removed features

        The `ToStoch` hub factory is gone.

        ### Unrelated

        Nothing about the oscillator here.
        """;

    public TwoVersions()
    {
        // Pages exist only where a test says so; every other read comes back absent.
        Content.Add(OldCommit, "docs/indicators/rsi.md", Page);
        Content.Add(OldCommit, "docs/indicators/stoch.md", "```csharp\nold.ToStoch();\n```");
        Content.Add(NewCommit, "docs/indicators/stoch.md", "```csharp\nnew.ToStoch();\n```");
        Content.Add(OldCommit, "docs/migration/v3.md", Guide);
        Content.Add(NewCommit, "docs/indicators/indy-math.md", "```csharp\nbars.Plus(2);\n```");

        Old = LibraryGuidance.Load(LibraryPackage.Open(PackageFolder("3.0.4")), Content);
        New = LibraryGuidance.Load(LibraryPackage.Open(PackageFolder("3.1.0")), Content);
    }

    internal FakeContent Content { get; } = new();

    internal LibraryGuidance Old { get; }

    internal LibraryGuidance New { get; }

    internal static string PackageFolder(string version) =>
        Path.Combine(PackageRoot, "facioquo.stock.indicators", version);

    internal static string PackageRoot =>
        typeof(TwoVersions).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(static a => a.Key == "NuGetPackageRoot").Value
        ?? throw new InvalidOperationException("The test project sets no NuGetPackageRoot.");

    public void Dispose()
    {
        Old.Dispose();
        New.Dispose();
    }
}

/// <summary>Serves repository files from memory and records every read.</summary>
internal sealed class FakeContent : IVersionedContent
{
    private readonly Dictionary<(string Commit, string Path), string> _files = [];

    public string Origin(Uri repository, string commit) => "served by the test";

    internal List<(string Commit, string Path)> Reads { get; } = [];

    internal void Add(string commit, string path, string text) => _files[(commit, path)] = text;

    public Task<VersionedFile> GetAsync(Uri repository, string commit, string path, CancellationToken cancellationToken)
    {
        lock (Reads)
        {
            Reads.Add((commit, path));
        }

        return Task.FromResult(_files.TryGetValue((commit, path), out string? text)
            ? new VersionedFile(ContentState.Found, text)
            : new VersionedFile(ContentState.Absent));
    }
}

// Serves a fixed outcome per path; any other path is absent.
internal sealed class ScriptedContent(Dictionary<string, VersionedFile> files) : IVersionedContent
{
    public string Origin(Uri repository, string commit) => "served by the test";

    public Task<VersionedFile> GetAsync(Uri repository, string commit, string path, CancellationToken cancellationToken) =>
        Task.FromResult(files.GetValueOrDefault(path) ?? new VersionedFile(ContentState.Absent));
}

/// <summary>Fails every read until told to recover, then serves one page; counts reads.</summary>
internal sealed class FlakyContent : IVersionedContent
{
    private int _reads;

    public string Origin(Uri repository, string commit) => "served by the test";

    internal bool Recovered { get; set; }

    internal int Reads => _reads;

    internal TaskCompletionSource? Gate { get; set; }

    public async Task<VersionedFile> GetAsync(Uri repository, string commit, string path, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _reads);

        if (Gate is { } gate)
        {
            await gate.Task.ConfigureAwait(false);
        }

        return !Recovered ? new VersionedFile(ContentState.Unreadable)
            : path == "docs/indicators/rsi.md" ? new VersionedFile(ContentState.Found, "```csharp\nbars.ToRsi();\n```")
            : new VersionedFile(ContentState.Absent);
    }
}

[TestClass]
public sealed class LibraryGuidanceTests(TestContext testContext)
{
    private static readonly TwoVersions Versions = new();

    [ClassCleanup]
    public static void UnloadVersions()
    {
        Versions.Dispose();

        if (Described.IsValueCreated)
        {
            Described.Value.Dispose();
        }
    }

    [TestMethod]
    public void Overview_NamesEachVersionsOwnTargetFrameworksAndCommit()
    {
        Assert.Contains("3.0.4 ships libraries for net8.0, net9.0, net10.0", Versions.Old.Overview, StringComparison.Ordinal);
        Assert.Contains("facioquo/stock-indicators-dotnet@80a1e98", Versions.Old.Overview, StringComparison.Ordinal);
        Assert.Contains("3.1.0 ships libraries for net10.0, net11.0", Versions.New.Overview, StringComparison.Ordinal);
        Assert.Contains("facioquo/stock-indicators-dotnet@246bedb", Versions.New.Overview, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("PLUS-SERIES")]
    [DataRow("MINUS-SERIES")]
    [DataRow("TIMES-SERIES")]
    [DataRow("DIVIDED-BY-SERIES")]
    [DataRow("MAX-WITH")]
    [DataRow("MIN-WITH")]
    public async Task TwoSeriesIndyMathIds_AreOnlyIn310(string id)
    {
        Assert.DoesNotContain(id, Versions.Old.IndicatorIds);
        Assert.Contains(id, Versions.New.IndicatorIds);

        IndicatorGuidance old = await Versions.Old.DescribeAsync(id, cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        GuidanceSection missing = Assert.ContainsSingle(old.Sections);
        Assert.IsTrue(missing.IsMissing);
        Assert.Contains($"has no indicator with id {id}", old.Markdown, StringComparison.Ordinal);
        Assert.Contains("No other version's content is used", old.Markdown, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_TwoSeriesPlus_ReadsTheSeriesOverloadOnly()
    {
        IndicatorGuidance plus = await Versions.New.DescribeAsync("PLUS-SERIES", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        string methods = Text(plus["Methods"]);
        Assert.Contains("Series: `IReadOnlyList<MathResult> Plus(this IReadOnlyList<IReusable> basisSource, IReadOnlyList<IReusable> otherSource)`", methods, StringComparison.Ordinal);
        Assert.DoesNotContain("double", methods, StringComparison.Ordinal);
        Assert.DoesNotContain("lookback", Text(plus["Validation"]), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_CatalogNameAndCategory_DifferBetweenVersions()
    {
        IndicatorGuidance old = await Versions.Old.DescribeAsync("CORR", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);
        IndicatorGuidance current = await Versions.New.DescribeAsync("CORR", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.StartsWith("Correlation, category Oscillator,", old["Indicator"].Text, StringComparison.Ordinal);
        Assert.StartsWith("Correlation Coefficient, category PriceCharacteristic,", current["Indicator"].Text, StringComparison.Ordinal);
        Assert.Contains("3.0.4 catalog", old["Indicator"].Source, StringComparison.Ordinal);
        Assert.Contains("3.1.0 catalog", current["Indicator"].Source, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_Rsi_AnswersFromThePackagesCatalogAndXmlDocs()
    {
        IndicatorGuidance rsi = await Versions.New.DescribeAsync("rsi", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("RSI", rsi.Id);
        Assert.Contains("`IReadOnlyList<RsiResult> ToRsi(this IReadOnlyList<IReusable> source, int lookbackPeriods = 14)`", Text(rsi["Methods"]), StringComparison.Ordinal);
        Assert.Contains("`lookbackPeriods` (Int32), default 14, range 1 to 250: Number of periods", Text(rsi["Parameters"]), StringComparison.Ordinal);
        Assert.Contains("`ArgumentOutOfRangeException`: Thrown when the lookback periods are less than 1.", Text(rsi["Validation"]), StringComparison.Ordinal);
        Assert.Contains("- `Rsi` (RSI): RSI value.", Text(rsi["Results"]), StringComparison.Ordinal);
        Assert.Contains($"lib/{Versions.New.Framework}/FacioQuo.Stock.Indicators.xml", rsi["Results"].Source, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_DocsPages_ComeFromEachVersionsOwnCommit()
    {
        IndicatorGuidance old = await Versions.Old.DescribeAsync("STOCH", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);
        IndicatorGuidance current = await Versions.New.DescribeAsync("STOCH", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("```csharp\nold.ToStoch();\n```", old["Examples"].Text);
        Assert.AreEqual("docs/indicators/stoch.md at facioquo/stock-indicators-dotnet@80a1e98, the commit FacioQuo.Stock.Indicators 3.0.4 was built from, served by the test", old["Examples"].Source);
        Assert.AreEqual("```csharp\nnew.ToStoch();\n```", current["Examples"].Text);
        Assert.Contains("From \"Removed features\":\n\nThe `ToStoch` hub factory is gone.", Text(old["Migration notes"]), StringComparison.Ordinal);
        Assert.DoesNotContain("Unrelated", Text(old["Migration notes"]), StringComparison.Ordinal);

        // 3.1.0's commit has no migration guide here; 3.0.4's is not used in its place.
        Assert.IsTrue(current["Migration notes"].IsMissing);
        Assert.Contains("docs/migration/v3.md at facioquo/stock-indicators-dotnet@246bedb", current["Migration notes"].Source, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_PageOnlyAtAnotherVersionsCommit_IsMissing()
    {
        IndicatorGuidance old = await Versions.Old.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);
        IndicatorGuidance current = await Versions.New.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains("bars.ToRsi(lookbackPeriods);", Text(old["Examples"]), StringComparison.Ordinal);
        Assert.Contains("You must have at least `N+100` periods", Text(old["Warmup and convergence"]), StringComparison.Ordinal);
        Assert.Contains("Convergence warning", Text(old["Warmup and convergence"]), StringComparison.Ordinal);
        Assert.DoesNotContain("## Response", Text(old["Warmup and convergence"]), StringComparison.Ordinal);

        Assert.IsTrue(current["Examples"].IsMissing);
        Assert.IsTrue(current["Warmup and convergence"].IsMissing);
        Assert.Contains("## Examples\n\nMissing from this version's source below. No other version's content is used in its place.\n\nSource: docs/indicators/rsi.md at facioquo/stock-indicators-dotnet@246bedb", current.Markdown, StringComparison.Ordinal);
        Assert.Contains((TwoVersions.NewCommit, "docs/indicators/rsi.md"), Versions.Content.Reads);
    }

    [TestMethod]
    public async Task DescribeAsync_PageNamedAfterDeclaringType_IsFound()
    {
        IndicatorGuidance plus = await Versions.New.DescribeAsync("PLUS", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("```csharp\nbars.Plus(2);\n```", plus["Examples"].Text);
        Assert.StartsWith("docs/indicators/indy-math.md at ", plus["Examples"].Source, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_EnumDefault_NamesTheMember()
    {
        IndicatorGuidance renko = await Versions.New.DescribeAsync("RENKO-ATR", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains("`endType` (enum), default 0 (Close), options 0 = Close, 1 = HighLow", Text(renko["Parameters"]), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_UnreadableSource_SaysUnreadAndRetriesNextTime()
    {
        FlakyContent content = new();
        using LibraryGuidance guidance = LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0")), content);

        IndicatorGuidance offline = await guidance.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains(" ToRsi(this ", Text(offline["Methods"]), StringComparison.Ordinal);
        Assert.IsFalse(offline["Parameters"].IsMissing);
        Assert.IsTrue(offline["Examples"].Unreadable);
        Assert.IsFalse(offline["Examples"].IsMissing);
        Assert.IsTrue(offline["Migration notes"].Unreadable);
        Assert.Contains("## Examples\n\nThe source below could not be read, so this part is unknown", offline.Markdown, StringComparison.Ordinal);

        content.Recovered = true;
        IndicatorGuidance online = await guidance.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("```csharp\nbars.ToRsi();\n```", online["Examples"].Text);
        Assert.IsTrue(online["Migration notes"].IsMissing);
    }

    [TestMethod]
    public async Task DescribeAsync_OneCallerCancels_OtherCallerStillGetsTheRead()
    {
        FlakyContent content = new() { Recovered = true, Gate = new TaskCompletionSource() };
        using LibraryGuidance guidance = LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0")), content);
        using CancellationTokenSource cancel = new();

        Task<IndicatorGuidance> cancelled = guidance.DescribeAsync("RSI", cancellationToken: cancel.Token);
        Task<IndicatorGuidance> waiting = guidance.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken);
        await cancel.CancelAsync().ConfigureAwait(false);
        content.Gate.SetResult();

        await Assert.ThrowsAsync<OperationCanceledException>(() => cancelled).ConfigureAwait(false);
        Assert.AreEqual("```csharp\nbars.ToRsi();\n```", (await waiting.ConfigureAwait(false))["Examples"].Text);

        // One shared read per file: the RSI page and the migration guide.
        Assert.AreEqual(2, content.Reads);
    }

    [TestMethod]
    public async Task DescribeAsync_OnlyCallerCancelledAndReadFailed_NextAskReadsAgain()
    {
        FlakyContent content = new() { Gate = new TaskCompletionSource() };
        using LibraryGuidance guidance = LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0")), content);
        using CancellationTokenSource cancel = new();

        Task<IndicatorGuidance> cancelled = guidance.DescribeAsync("RSI", cancellationToken: cancel.Token);
        await cancel.CancelAsync().ConfigureAwait(false);
        await Assert.ThrowsAsync<OperationCanceledException>(() => cancelled).ConfigureAwait(false);
        content.Gate.SetResult();
        content.Recovered = true;

        IndicatorGuidance next = await guidance.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("```csharp\nbars.ToRsi();\n```", next["Examples"].Text);
    }

    [TestMethod]
    public async Task DescribeAsync_FirstPageCandidateUnreadable_DoesNotShowTheNext()
    {
        ScriptedContent content = new(new Dictionary<string, VersionedFile>(StringComparer.Ordinal) {
            ["docs/indicators/plus.md"] = new(ContentState.Unreadable),
            ["docs/indicators/indy-math.md"] = new(ContentState.Found, "```csharp\nbars.Plus(2);\n```"),
        });
        using LibraryGuidance guidance = LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0")), content);

        IndicatorGuidance plus = await guidance.DescribeAsync("PLUS-SERIES", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(plus["Examples"].Unreadable);
        Assert.IsNull(plus["Examples"].Text);
        Assert.StartsWith("docs/indicators/plus.md at ", plus["Examples"].Source, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_LaterPageCandidateUnreadable_NamesThatCandidate()
    {
        ScriptedContent content = new(new Dictionary<string, VersionedFile>(StringComparer.Ordinal) {
            ["docs/indicators/indy-math.md"] = new(ContentState.Unreadable),
        });
        using LibraryGuidance guidance = LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0")), content);

        IndicatorGuidance plus = await guidance.DescribeAsync("PLUS-SERIES", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(plus["Examples"].Unreadable);
        Assert.StartsWith("docs/indicators/indy-math.md at ", plus["Examples"].Source, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_PageWithoutWarmupOrMigrationMention_SaysWhatWasChecked()
    {
        IndicatorGuidance old = await Versions.Old.DescribeAsync("STOCH", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);
        IndicatorGuidance rsi = await Versions.Old.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("The page has no \"Historical price bars requirements\" section and no convergence note.", old["Warmup and convergence"].Text);
        Assert.AreEqual("No paragraph of the v3 migration guide names any of `RSI`, `ToRsi`, `Rsi`, `/indicators/rsi`.", rsi["Migration notes"].Text);
    }

    [TestMethod]
    public void Load_PreferredFrameworkThisRuntimeCannotLoad_UsesNewestItCan()
    {
        using LibraryGuidance guidance = LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0")), Versions.Content, "net99.0");

        Assert.AreEqual($"net{Environment.Version.Major}.0", guidance.Framework);
    }

    [TestMethod]
    public void Load_OnlyNonNetFrameworks_IsNotSupported()
    {
        LibraryPackage package = new(TwoVersions.PackageFolder("3.1.0"), "3.1.0", ["netstandard2.0", "net48", "net10.0-windows7.0"], null, null);

        NotSupportedException error = Assert.ThrowsExactly<NotSupportedException>(() => LibraryGuidance.Load(package, Versions.Content, "netstandard2.0"));

        Assert.Contains("can load none of them", error.Message, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Load_ResolvedTargetWhoseFolderHoldsAnotherVersion_Throws()
    {
        TargetResolution target = new("net10.0", "3.1.0", "[3.1.0, )", CentrallyManaged: false, TwoVersions.PackageFolder("3.0.4"));

        InvalidOperationException error = Assert.ThrowsExactly<InvalidOperationException>(() => LibraryGuidance.Load(target, Versions.Content));

        Assert.Contains("holds FacioQuo.Stock.Indicators 3.0.4, not the resolved 3.1.0", error.Message, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ListIndicatorsAsync_Query_NarrowsToMatchingIds()
    {
        string list = await Versions.New.ListIndicatorsAsync("stoch", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains("- STOCH: Stochastic Oscillator", list, StringComparison.Ordinal);
        Assert.Contains("- STOCH-RSI:", list, StringComparison.Ordinal);
        Assert.DoesNotContain("- RSI:", list, StringComparison.Ordinal);
        Assert.Contains($"Source: FacioQuo.Stock.Indicators 3.1.0 catalog (lib/{Versions.New.Framework}/FacioQuo.Stock.Indicators.dll)", list, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ListIndicatorsAsync_Query_MatchesCategoriesAndSaysWhatItSearched()
    {
        string list = await Versions.New.ListIndicatorsAsync("trend", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains("- ADX: Average Directional Index (ADX) (PriceTrend;", list, StringComparison.Ordinal);
        Assert.Contains("Only ids, names, and categories were searched", list, StringComparison.Ordinal);
        Assert.DoesNotContain("were searched", await Versions.New.ListIndicatorsAsync(cancellationToken: testContext.CancellationToken).ConfigureAwait(false), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("trend strength", "ADX", "RSI")]
    [DataRow("indicators that measure volatility", "ATR", "ADX")]
    [DataRow("rsi", "RSI", "HURST")]
    public async Task ListIndicatorsAsync_Purpose_MatchesPageDescriptionsByWord(string query, string expected, string other)
    {
        string list = await WithDescriptions().ListIndicatorsAsync(query, testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains($"- {expected}:", list, StringComparison.Ordinal);
        Assert.DoesNotContain($"- {other}:", list, StringComparison.Ordinal);
        Assert.DoesNotContain("No indicator matches every word", list, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("oscillators", "RSI")]
    [DataRow("volatilities", "ATR")]
    public async Task ListIndicatorsAsync_Plural_MatchesTheSingular(string query, string expected) =>
        Assert.Contains($"- {expected}:", await WithDescriptions().ListIndicatorsAsync(query, testContext.CancellationToken).ConfigureAwait(false), StringComparison.Ordinal);

    [TestMethod]
    public async Task ListIndicatorsAsync_CommonWordBesideARareOne_KeepsWhatTheRareOneMatches()
    {
        string list = await WithDescriptions().ListIndicatorsAsync("how gaps trend", testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains("- ATR:", list, StringComparison.Ordinal);
        Assert.DoesNotContain("- ADX:", list, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ListIndicatorsAsync_SomePagesUnreadable_SaysTheSearchWasPartial()
    {
        ScriptedContent content = new(new() {
            ["docs/indicators/atr.md"] = new(ContentState.Found, "---\ndescription: A measure of volatility.\n---\n"),
            ["docs/indicators/adx.md"] = VersionedFile.Unreadable,
        });
        using LibraryGuidance library = LibraryGuidance.Load(Versions.New.Package, content);

        string list = await library.ListIndicatorsAsync("volatility", testContext.CancellationToken).ConfigureAwait(false);

        Assert.Contains("- ATR:", list, StringComparison.Ordinal);
        Assert.Contains("The search was partial: the pages of 1 of", list, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_ParagraphEndingInAColon_KeepsAllButAOneSentenceLeadIn()
    {
        FakeContent content = new();
        content.Add(TwoVersions.NewCommit, "docs/indicators/rsi.md", """
            # RSI

            ::: stream
            Subscribe to a `BarHub`, such as v3.1.0's:

            ```csharp
            hub.ToRsiHub();
            ```

            A late bar recalculates every later result. This streams both:

            ```csharp
            hub.Both();
            ```
            :::
            """);
        using LibraryGuidance library = LibraryGuidance.Load(Versions.New.Package, content);

        IndicatorGuidance rsi = await library.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("### Stream\n\nA late bar recalculates every later result. This streams both:", rsi["Behavior and limits"].Text);
    }

    [TestMethod]
    public async Task DescribeAsync_CodeInANoteOrResponse_StaysAFencedExample()
    {
        FakeContent content = new();
        content.Add(TwoVersions.NewCommit, "docs/indicators/rsi.md", """
            # RSI

            ::: info Compound hub
            ```csharp
            hub.Nested();
            ```
            :::

            ## Response

            ::: stream
            ```csharp
            IReadOnlyList<RsiResult> results = observer.Results;
            ```
            :::

            ```csharp
            var some = results.Condense();
            ```
            """);
        using LibraryGuidance library = LibraryGuidance.Load(Versions.New.Package, content);

        IndicatorGuidance rsi = await library.DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(
            "Compound hub:\n\n```csharp\nhub.Nested();\n```\n\n```csharp\nvar some = results.Condense();\n```",
            rsi["Examples"].Text);
    }

    [TestMethod]
    public async Task ListIndicatorsAsync_NoIndicatorMatchesEveryWord_GivesTheClosestAndSaysSo()
    {
        string list = await WithDescriptions().ListIndicatorsAsync("volatility gaps zzz", testContext.CancellationToken).ConfigureAwait(false);

        Assert.StartsWith("No indicator matches every word; these are the closest.\n\n- ATR:", list, StringComparison.Ordinal);
        Assert.Contains(". A measure of volatility & gaps.\n", list, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_StyledPage_LabelsNotesAndExamplesByStyle()
    {
        IndicatorGuidance rsi = await WithDescriptions().DescribeAsync("RSI", cancellationToken: testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("An oscillator.", rsi["What it measures"].Text);
        Assert.AreEqual(
            "### Series\n\n```csharp\nbars.ToRsi(14);\n```\n\n### Stream\n\n```csharp\nbarHub.ToRsiHub(14);\n```",
            rsi["Examples"].Text);
        Assert.AreEqual(
            "🖌️ Repaint warning: The last value repaints.\n\n### Series\n\n- One result per bar.\n\n### Stream\n\n🚩 Fixed size only: Nested note.\n\n- Late bars are recalculated.",
            rsi["Behavior and limits"].Text);
    }

    [TestMethod]
    public async Task DescribeAsync_OneStyle_LeavesTheOthersOut()
    {
        IndicatorGuidance rsi = await WithDescriptions().DescribeAsync("RSI", IndicatorStyle.Stream, testContext.CancellationToken).ConfigureAwait(false);

        Assert.StartsWith("- Stream: ", Text(rsi["Methods"]), StringComparison.Ordinal);
        Assert.DoesNotContain("Series", Text(rsi["Methods"]), StringComparison.Ordinal);
        Assert.DoesNotContain("### Series", rsi.Markdown, StringComparison.Ordinal);
        Assert.Contains("Repaint warning", rsi.Markdown, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DescribeAsync_StyleTheIndicatorLacks_SaysSo()
    {
        IndicatorGuidance zigZag = await Versions.New.DescribeAsync("ZIGZAG", IndicatorStyle.Buffer, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("This indicator has no Buffer style in this version.", zigZag["Methods"].Text);
        Assert.IsNotNull(zigZag["Parameters"].Text);
    }

    [TestMethod]
    public void Load_TargetFrameworkThisRuntimeCanLoad_ReadsThatFramework()
    {
        using LibraryGuidance net8 = LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.0.4")), Versions.Content, "net8.0");

        Assert.AreEqual("net8.0", net8.Framework);
        Assert.AreEqual("net10.0", Versions.Old.Framework);
    }

    [TestMethod]
    public void Load_ResolvedTargetWithPackageFolder_LoadsThatVersion()
    {
        TargetResolution target = new("net10.0", "3.1.0", "[3.1.0, )", CentrallyManaged: false, TwoVersions.PackageFolder("3.1.0"));

        using LibraryGuidance guidance = LibraryGuidance.Load(target, Versions.Content);

        Assert.AreEqual("3.1.0", guidance.Package.Version);
    }

    [TestMethod]
    public void Load_ResolvedTargetWithoutPackageFolder_SaysToRestore()
    {
        TargetResolution target = new("net10.0", "3.1.0", "[3.1.0, )", CentrallyManaged: false);

        InvalidOperationException error = Assert.ThrowsExactly<InvalidOperationException>(() => LibraryGuidance.Load(target, Versions.Content));

        Assert.Contains("dotnet restore", error.Message, StringComparison.Ordinal);
    }

    private static LibraryGuidance WithDescriptions() => Described.Value;

    private static readonly Lazy<LibraryGuidance> Described = new(static () => {
        FakeContent content = new();
        content.Add(TwoVersions.NewCommit, "docs/indicators/adx.md", "---\ndescription: Measures the strength of price trends.\n---\n");
        content.Add(TwoVersions.NewCommit, "docs/indicators/atr.md", "---\ndescription: A measure of volatility &amp; gaps.\n---\n");
        content.Add(TwoVersions.NewCommit, "docs/indicators/hurst.md", "---\ndescription: Finds mean reversion.\n---\n");
        content.Add(TwoVersions.NewCommit, "docs/indicators/rsi.md", """
            ---
            title: RSI
            description: An oscillator.
            ---

            # RSI

            <StyleSwitch />

            ::: series

            ```csharp
            bars.ToRsi(14);
            ```

            :::

            ::: stream
            Subscribe to a `BarHub`:

            ```csharp
            barHub.ToRsiHub(14);
            ```

            ::: warning 🚩 Fixed size only
            Nested note.
            :::

            See [Stream hubs](/guide/styles/stream) for the full usage guide.
            :::

            ## Response

            ::: series

            ```csharp
            IReadOnlyList<RsiResult>
            ```

            - One result per bar.
            :::

            ::: stream
            - Late bars are recalculated.
            :::

            ::: warning 🚩 ⚞ Convergence warning
            Early values converge.
            :::

            ::: warning 🖌️ Repaint warning
            The last value repaints.
            :::

            ### `RsiResult`

            | property | description |
            | -------- | ----------- |
            | `Rsi`    | The value   |
            """);
        return LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0")), content);
    });

    private static string Text(GuidanceSection section)
    {
        Assert.IsNotNull(section.Text);
        return section.Text;
    }
}
