namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class VersionComparisonTests
{
    [TestMethod]
    public void Write_TheOtherWayAround_ReportsWhatTheOlderVersionLacksAsRemoved()
    {
        using TwoVersions versions = new();

        string text = VersionComparison.Write(versions.New, versions.Old, query: null);

        int removed = text.IndexOf("## Removed indicators", StringComparison.Ordinal);
        int added = text.IndexOf("## New indicators", StringComparison.Ordinal);
        Assert.IsInRange(removed, added, text.IndexOf("- PLUS-SERIES: ", StringComparison.Ordinal));
        Assert.Contains("Signatures don't show changes in calculated values.", text, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Write_SameVersion_FindsNothing()
    {
        using TwoVersions versions = new();

        string text = VersionComparison.Write(versions.New, versions.New, query: null);

        Assert.DoesNotContain("\n- ", text, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("BollingerBands")]
    [DataRow("ToBollingerBands")]
    [DataRow("BB")]
    public void IndicatorMatches_NamesItsCodeUses_FindTheCatalogEntry(string name)
    {
        using TwoVersions versions = new();

        Assert.IsTrue(versions.New.IndicatorMatches("BB", name));
        Assert.IsFalse(versions.New.IndicatorMatches("RSI", name));
    }

    [TestMethod]
    public void PublicMembers_CoverEnumValuesAndWhatDerivedClassesUse()
    {
        using TwoVersions versions = new();
        List<PublicMember> members = [.. versions.New.PublicCode.Members];

        Assert.IsTrue(members.Exists(static m => m is { Type: "EndType", Name: "HighLow" } && m.Signature.StartsWith("HighLow = ", StringComparison.Ordinal)));
        Assert.IsTrue(members.Exists(static m => m.Type == "StreamHub" && m.Signature.StartsWith("protected ", StringComparison.Ordinal)));
        Assert.IsFalse(members.Exists(static m => m.Name is "EqualityContract" or "PrintMembers" or "value__"));
    }

    [TestMethod]
    public void WriteAccessible_WritesWhatConsumersCanNameOnly()
    {
        string?[] written = [.. typeof(Sample)
            .GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly)
            .Select(CSharpSignature.WriteAccessible)
            .Where(static s => s is not null)
            .Order(StringComparer.Ordinal)];

        Assert.AreSequenceEqual(
            (string[])[
                "const int Limit = 3",
                "event EventHandler Changed",
                "int Size { get; protected set; }",
                "protected int Count { get; }",
                "protected new Sample()",
                "protected void Reset()",
            ], written);
    }

    private abstract class Sample
    {
        public const int Limit = 3;

        protected Sample() => Changed?.Invoke(this, EventArgs.Empty);

        public event EventHandler? Changed;

        public int Size { get; protected set; }

        protected int Count => Size + Hidden;

        private int Hidden { get; } = Limit;

        protected void Reset() => Size = 0;

        internal void Skip() => Reset();
    }

    [TestMethod]
    public void Write_BothVersions_StaysShortEnoughToRead()
    {
        using TwoVersions versions = new();

        Assert.IsLessThan(20_000, VersionComparison.Write(versions.Old, versions.New, query: null).Length);
    }

    [TestMethod]
    public void ReleaseNotes_QuotesAllButTheGuidanceServersPart()
    {
        const string notes = "Release page: https://example.com/3.3.0\n\n## What's Changed\n\n### Guidance server\n\n- Faster\n\n```bash\n# not a heading\n```\n\n### Fixes\n\n- RSI";
        LibraryPackage package = new("folder", "3.3.0", [], null, null, notes);

        Assert.EndsWith("\n\n> ## What's Changed\n> \n> ### Fixes\n> \n> - RSI\n", VersionComparison.ReleaseNotes(package, query: null), StringComparison.Ordinal);
        Assert.Contains("omit query", VersionComparison.ReleaseNotes(package, "Rsi"), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("Release page: https://example.com/3.3.0")]
    [DataRow("Release page: https://example.com/3.3.0\n\n### Guidance server\n\n- Faster")]
    public void ReleaseNotes_NothingAboutTheLibrary_SaysNothing(string? notes)
    {
        LibraryPackage package = new("folder", "3.3.0", [], null, null, notes);

        Assert.AreEqual(string.Empty, VersionComparison.ReleaseNotes(package, query: null));
        Assert.AreEqual(string.Empty, VersionComparison.ReleaseNotes(package, "Rsi"));
    }

    [TestMethod]
    public void ReleaseNotes_TooLong_AreCutAtALineAndLinked()
    {
        LibraryPackage package = new("folder", "3.3.0", [], null, null, string.Join('\n', Enumerable.Repeat("- A fix", 3_000)));

        string text = VersionComparison.ReleaseNotes(package, query: null);

        Assert.IsLessThan(12_000, text.Length);
        Assert.EndsWith("\n> - A fix\n\nThe notes go on: read the rest at https://github.com/facioquo/stock-indicators-dotnet/releases/tag/3.3.0\n", text, StringComparison.Ordinal);
    }

    [TestMethod]
    public void CodeChanges_TypeWithoutMembers_IsReportedRemoved()
    {
        string text = VersionComparison.CodeChanges(
            Code([], ("IQuote", Type("Rename `IQuote` to `IBar`")), ("Row", Type(null, "IQuote", "IReusable")), ("IReusable", Type())),
            Code([], ("Row", Type()), ("IReusable", Type())),
            query: null);

        Assert.Contains("- `IQuote`: Rename `IQuote` to `IBar`\n", Section(text, "Removed types"), StringComparison.Ordinal);
        Assert.Contains("- `Row`: `IReusable`\n", Section(text, "Base types"), StringComparison.Ordinal);
    }

    [TestMethod]
    public void CodeChanges_MemberMovedToABaseType_IsNotRemoved()
    {
        PublicType inherits = new("class", null, ["Hub"], ["void Rebuild()"], []);

        string text = VersionComparison.CodeChanges(
            Code([Member("PivotsHub", "Rebuild", "void Rebuild()")], ("PivotsHub", Type())),
            Code([], ("PivotsHub", inherits)),
            query: null);

        Assert.DoesNotContain("\n- ", text, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("", "static ", true)]
    [DataRow("virtual ", "", true)]
    [DataRow("virtual ", "abstract ", true)]
    [DataRow("", "required ", true)]
    [DataRow("", "virtual ", false)]
    [DataRow("required ", "", false)]
    [DataRow("abstract ", "virtual ", false)]
    public void CodeChanges_Modifiers_ReportsTheOnesThatBreakCode(string before, string after, bool reported)
    {
        string text = VersionComparison.CodeChanges(
            Code([Member("Hub", "Run", "void Run()", before)], ("Hub", Type())),
            Code([Member("Hub", "Run", "void Run()", after)], ("Hub", Type())),
            query: null);

        Assert.AreEqual(reported, Section(text, "Changed modifiers").Contains($"`{before}void Run()` is now `{after}void Run()`", StringComparison.Ordinal));
    }

    [TestMethod]
    public void CodeChanges_NewAbstractMember_IsSetApartFromOtherNewMembers()
    {
        string text = VersionComparison.CodeChanges(
            Code([], ("Hub", Type())),
            Code([Member("Hub", "Run", "void Run()", "abstract "), Member("Hub", "Stop", "void Stop()"), Member("New", "Go", "void Go()", "abstract ")], ("Hub", Type()), ("New", Type())),
            query: null);

        Assert.Contains("- `Hub`: `abstract void Run()`", Section(text, "New members that derived"), StringComparison.Ordinal);
        Assert.DoesNotContain("New`", Section(text, "New members that derived"), StringComparison.Ordinal);
        Assert.Contains("- `Hub`: Stop\n- `New`: Go\n", Section(text, "New members\n"), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("class", "sealed class", true)]
    [DataRow("class", "abstract class", true)]
    [DataRow("class", "struct", true)]
    [DataRow("sealed class", "class", false)]
    public void CodeChanges_TypeDeclaration_ReportsWhatBreaksCode(string before, string after, bool reported)
    {
        string text = VersionComparison.CodeChanges(
            Code([], ("Hub", Type() with { Kind = before })),
            Code([], ("Hub", Type() with { Kind = after })),
            query: null);

        Assert.AreEqual(reported, Section(text, "Changed modifiers").Contains($"- `Hub`: `{before}` is now `{after}`", StringComparison.Ordinal));
    }

    [TestMethod]
    public void CodeChanges_BaseTypeArgumentChanges_ReportsBothForms()
    {
        string text = VersionComparison.CodeChanges(
            Code([], ("Hubs", Type(null, "Collection<IQuote>"))),
            Code([], ("Hubs", Type(null, "Collection<IBar>"))),
            query: null);

        Assert.Contains("- `Hubs`: `Collection<IQuote>` is now `Collection<IBar>`\n", Section(text, "Base types"), StringComparison.Ordinal);
    }

    [TestMethod]
    public void CodeChanges_InterfaceGainsABaseInterface_ListsTheMembersToSupply()
    {
        PublicType gains = new("interface", null, ["IRow"], ["int Row { get; }"], [("IRow", "int Row { get; }"), ("IRow", "int Id { get; }")]);

        string text = VersionComparison.CodeChanges(
            Code([Member("IHub", "Id", "int Id { get; }", "abstract ")], ("IHub", Type() with { Kind = "interface" })),
            Code([], ("IHub", gains with { Inherited = ["int Row { get; }", "int Id { get; }"] })),
            query: null);

        string supply = Section(text, "New members that derived");
        Assert.Contains("- `IHub`: `int Row { get; }`, from its new base `IRow`", supply, StringComparison.Ordinal);
        Assert.DoesNotContain("int Id", supply, StringComparison.Ordinal);
    }

    [TestMethod]
    public void CodeChanges_MemberToSupplyMovesToANewBase_IsNotReported()
    {
        string text = VersionComparison.CodeChanges(
            Code([], ("Hub", Type(null, "Base") with { ToSupply = [("Base", "void Run()")] })),
            Code([], ("Hub", Type(null, "Base", "Middle") with { ToSupply = [("Middle", "void Run()")] })),
            query: null);

        Assert.Contains("None.", Section(text, "New members that derived"), StringComparison.Ordinal);
    }

    [TestMethod]
    public void Describe_ReadsKindBasesAndMembersToSupply()
    {
        PublicType list = LibraryGuidance.Describe([typeof(IReadOnlyList<int>)]);

        Assert.AreEqual("interface", list.Kind);
        Assert.Contains("IReadOnlyCollection<int>", list.Bases);
        Assert.Contains(("IReadOnlyCollection<int>", "int Count { get; }"), list.ToSupply);
        Assert.Contains(("MethodBase", "ParameterInfo[] GetParameters()"), LibraryGuidance.Describe([typeof(System.Reflection.MethodInfo)]).ToSupply);
        Assert.Contains(("Required", "int Size { get; init; }"), LibraryGuidance.Describe([new RequiredToo { Size = 1 }.GetType()]).ToSupply);
        Assert.AreEqual("static class", CSharpSignature.Kind(typeof(Math)));
        Assert.AreEqual("abstract class", CSharpSignature.Kind(typeof(Stream)));
        Assert.AreEqual("sealed class", CSharpSignature.Kind(typeof(string)));
        Assert.AreEqual("struct", CSharpSignature.Kind(typeof(DateTime)));
    }

    [TestMethod]
    public void ObsoleteOn_TypeWithRequiredMembers_KeepsOnlyTheAuthorsOwn()
    {
        System.Reflection.ConstructorInfo[] constructors = new Required { Size = 1 }.GetType().GetConstructors();

        Assert.IsNull(LibraryGuidance.ObsoleteOn(constructors.Single(static c => c.GetParameters().Length == 0)));
        Assert.AreEqual("Use Create", LibraryGuidance.ObsoleteOn(constructors.Single(static c => c.GetParameters().Length == 1))?.Message);
    }

    private sealed class RequiredToo : Required;

    private class Required
    {
        public Required()
        {
        }

        [Obsolete("Use Create")]
        public Required(int size) => Size = size;

        public required int Size { get; init; }
    }

    [TestMethod]
    public void CodeChanges_AbstractPropertyLosesItsSetter_IsOnlyReportedAsReadOnly()
    {
        string text = VersionComparison.CodeChanges(
            Code([Member("ISmi", "Size", "int Size { get; set; }", "abstract ")], ("ISmi", Type())),
            Code([Member("ISmi", "Size", "int Size { get; }", "abstract ")], ("ISmi", Type())),
            query: null);

        Assert.Contains("- `ISmi`: Size", Section(text, "Properties that can no longer"), StringComparison.Ordinal);
        Assert.Contains("None.", Section(text, "New members that derived"), StringComparison.Ordinal);
    }

    [TestMethod]
    public void CodeChanges_ObsoleteMemberBecomesAnError_SaysItNoLongerCompiles()
    {
        PublicMember was = new("Hub", "Run", "void Run()", string.Empty, "Use Go", ObsoleteIsError: false);

        string text = VersionComparison.CodeChanges(Code([was], ("Hub", Type())), Code([was with { ObsoleteIsError = true }], ("Hub", Type())), query: null);

        Assert.Contains("- `Hub`: `void Run()`. Use Go", Section(text, "Obsolete members that no longer"), StringComparison.Ordinal);
        Assert.Contains("None.", Section(text, "Newly obsolete"), StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("int Size { get; set; }", "int Size { get; }")]
    [DataRow("int Size { get; protected init; }", "int Size { get; }")]
    [DataRow("int Size { get; }", null)]
    public void ReadOnly_DropsTheSetterAndItsAccess(string signature, string? expected) =>
        Assert.AreEqual(expected, VersionComparison.ReadOnly(signature));

    private static PublicCode Code(PublicMember[] members, params (string Name, PublicType Type)[] types) =>
        new(members, types.ToDictionary(static t => t.Name, static t => t.Type, StringComparer.Ordinal));

    private static PublicType Type(string? obsolete = null, params string[] bases) => new("class", obsolete, [.. bases], [], []);

    private static PublicMember Member(string type, string name, string signature, string modifiers = "") =>
        new(type, name, signature, modifiers, Obsolete: null, ObsoleteIsError: false);

    private static string Section(string text, string title)
    {
        int start = text.IndexOf($"## {title}", StringComparison.Ordinal);
        int end = text.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        return end < 0 ? text[start..] : text[start..end];
    }

    [TestMethod]
    [DataRow("3.0.4", "3.1.0")]
    [DataRow("3.9.0", "3.10.0")]
    [DataRow("3.1.1-preview.1", "3.1.1")]
    [DataRow("3.1.1-preview.9", "3.1.1-preview.10")]
    [DataRow("3.1.1-alpha", "3.1.1-preview")]
    [DataRow("3.1.1-preview", "3.1.1-preview.1")]
    public void Compare_OlderThenNewer_IsNegativeAndReversesCleanly(string older, string newer)
    {
        Assert.IsNegative(NuGetVersionComparer.Instance.Compare(older, newer));
        Assert.IsPositive(NuGetVersionComparer.Instance.Compare(newer, older));
        Assert.AreEqual(0, NuGetVersionComparer.Instance.Compare(newer, newer));
    }
}
