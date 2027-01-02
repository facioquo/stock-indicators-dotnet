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
