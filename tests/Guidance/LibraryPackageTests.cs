namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class LibraryPackageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("package-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [TestMethod]
    public void Open_RestoredPackage_ReadsVersionFrameworksAndCommit()
    {
        LibraryPackage package = LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0"));

        Assert.AreEqual("3.1.0", package.Version);
        Assert.AreSequenceEqual(["net10.0", "net11.0"], package.TargetFrameworks);
        Assert.AreEqual(TwoVersions.NewCommit, package.RepositoryCommit);
        Assert.AreEqual("facioquo/stock-indicators-dotnet@246bedb", package.SourceName);
    }

    [TestMethod]
    [DataRow("<releaseNotes>\n### Fixes\n\n- RSI &lt; 100\n</releaseNotes>", "### Fixes\n\n- RSI < 100")]
    [DataRow("<releaseNotes />", null)]
    [DataRow("", null)]
    public void Open_ReleaseNotes_ReadsTheirText(string element, string? expected)
    {
        File.WriteAllText(Path.Combine(_root, "facioquo.stock.indicators.nuspec"), $"<package><metadata><version>3.3.0</version>{element}</metadata></package>");

        Assert.AreEqual(expected, LibraryPackage.Open(_root).ReleaseNotes);
    }

    [TestMethod]
    [DataRow("<package><metadata><id>FacioQuo.Stock.Indicators</id></metadata></package>", "has no version element")]
    [DataRow("<package><metadata>", "is not well-formed XML")]
    public void Open_BadNuspec_NamesTheFile(string nuspec, string expected)
    {
        File.WriteAllText(Path.Combine(_root, "facioquo.stock.indicators.nuspec"), nuspec);

        InvalidDataException error = Assert.ThrowsExactly<InvalidDataException>(() => LibraryPackage.Open(_root));

        Assert.Contains("facioquo.stock.indicators.nuspec", error.Message, StringComparison.Ordinal);
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("3.1.0", "3.1.0", true)]
    [DataRow("3.1.0.0", "3.1.0", true)]
    [DataRow("3.1.0+246bedb", "3.1.0", true)]
    [DataRow("3.1", "3.1.0", true)]
    [DataRow("3.2.0-beta.1", "3.2.0-BETA.1", true)]
    [DataRow("3.0.4", "3.1.0", false)]
    [DataRow("3.2.0-beta.1", "3.2.0", false)]
    [DataRow("3.1.0.5", "3.1.0", false)]
    [DataRow("3.2.0-beta.1+abc", "3.2.0-beta.1", true)]
    public void SameVersion_ComparesNormalizedVersions(string nuspec, string resolved, bool same) =>
        Assert.AreEqual(same, LibraryPackage.SameVersion(nuspec, resolved));

    [TestMethod]
    public void Open_FolderWithoutNuspec_Throws() =>
        Assert.ThrowsExactly<FileNotFoundException>(() => LibraryPackage.Open(_root));
}
