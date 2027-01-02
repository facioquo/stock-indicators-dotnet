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
        List<PublicMember> members = [.. versions.New.PublicMembers];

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

        CollectionAssert.AreEqual(
            (string[])[
                "const int Limit = 3",
                "event EventHandler Changed",
                "int Size { get; protected set; }",
                "protected int Count { get; }",
                "protected new Sample()",
                "protected void Reset()",
            ],
            written);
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
