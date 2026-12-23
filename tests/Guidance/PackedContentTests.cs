namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class PackedContentTests(TestContext testContext) : IDisposable
{
    private static readonly Uri Repository = new("https://github.com/facioquo/stock-indicators-dotnet");

    private readonly string _folder = Directory.CreateTempSubdirectory("guidance-packed-").FullName;

    [TestMethod]
    public void Find_NoSourceManifest_ReturnsNull() => Assert.IsNull(PackedContent.Find(_folder));

    [TestMethod]
    [DataRow("""{ "repository": "https://github.com/facioquo/stock-indicators-dotnet" }""")]
    [DataRow("""{ "repository": "https://github.com/facioquo/stock-indicators-dotnet", "commit": 7 }""")]
    [DataRow("""[ "https://github.com/facioquo/stock-indicators-dotnet" ]""")]
    [DataRow("not json")]
    public void Find_InvalidManifest_ThrowsInvalidData(string manifest)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "docs"));
        File.WriteAllText(Path.Combine(_folder, "docs", "source.json"), manifest);

        Assert.ThrowsExactly<InvalidDataException>(() => PackedContent.Find(_folder));
    }

    [TestMethod]
    public async Task GetAsync_PackedPage_IsFound()
    {
        PackedContent content = Pack(TwoVersions.NewCommit, ("docs/indicators/rsi.md", "# RSI"));

        VersionedFile file = await content.GetAsync(Repository, TwoVersions.NewCommit, "docs/indicators/rsi.md", testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(new VersionedFile(ContentState.Found, "# RSI"), file);
        Assert.AreEqual("packed with this server", content.Origin(Repository, TwoVersions.NewCommit));
    }

    [TestMethod]
    public async Task GetAsync_PageNotPacked_IsAbsent()
    {
        PackedContent content = Pack(TwoVersions.NewCommit, ("docs/indicators/rsi.md", "# RSI"));

        VersionedFile file = await content.GetAsync(Repository, TwoVersions.NewCommit, "docs/indicators/renko-atr.md", testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ContentState.Absent, file.State);
    }

    [TestMethod]
    [DataRow("https://github.com/facioquo/stock-indicators-dotnet", TwoVersions.OldCommit)]
    [DataRow("https://github.com/someone/fork", TwoVersions.NewCommit)]
    public async Task GetAsync_AnotherCommitOrRepository_IsNeverAnsweredFromThePack(string repository, string commit)
    {
        PackedContent content = Pack(TwoVersions.NewCommit, ("docs/indicators/rsi.md", "# RSI"));

        VersionedFile file = await content.GetAsync(new Uri(repository), commit, "docs/indicators/rsi.md", testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ContentState.Unreadable, file.State);
        Assert.IsNull(file.Text);
        Assert.AreEqual("not packed with this server, which carries another release's pages; restarting the server after a restore or upgrade loads the matching release's, where one exists", content.Origin(new Uri(repository), commit));
    }

    [TestMethod]
    [DataRow("docs/../secret.txt")]
    [DataRow("docs/../docs/indicators/rsi.md")]
    public async Task GetAsync_PathOutsideDocs_IsAbsent(string path)
    {
        PackedContent content = Pack(TwoVersions.NewCommit, ("docs/indicators/rsi.md", "# RSI"));
        await File.WriteAllTextAsync(Path.Combine(_folder, "secret.txt"), "not documentation", testContext.CancellationToken).ConfigureAwait(false);

        VersionedFile file = await content.GetAsync(Repository, TwoVersions.NewCommit, path, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ContentState.Absent, file.State);
    }

    [TestMethod]
    public async Task GetAsync_AbsolutePath_IsAbsent()
    {
        PackedContent content = Pack(TwoVersions.NewCommit, ("docs/indicators/rsi.md", "# RSI"));
        string secret = Path.Combine(_folder, "secret.txt");
        await File.WriteAllTextAsync(secret, "not documentation", testContext.CancellationToken).ConfigureAwait(false);

        VersionedFile file = await content.GetAsync(Repository, TwoVersions.NewCommit, secret, testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(ContentState.Absent, file.State);
    }

    [TestMethod]
    public async Task Describe_FromPackedPages_NamesThePackAsTheSource()
    {
        PackedContent content = Pack(TwoVersions.NewCommit, ("docs/indicators/stoch.md", "```csharp\npacked.ToStoch();\n```"));
        using LibraryGuidance guidance = LibraryGuidance.Load(LibraryPackage.Open(TwoVersions.PackageFolder("3.1.0")), content);

        GuidanceSection examples = (await guidance.DescribeAsync("STOCH", testContext.CancellationToken).ConfigureAwait(false))["Examples"];

        Assert.IsNotNull(examples.Text);
        Assert.Contains("packed.ToStoch();", examples.Text, StringComparison.Ordinal);
        Assert.EndsWith("was built from, packed with this server", examples.Source, StringComparison.Ordinal);
        Assert.Contains("its documentation pages are packed with this server", guidance.Overview, StringComparison.Ordinal);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private PackedContent Pack(string commit, params (string Path, string Text)[] files)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "docs"));
        File.WriteAllText(Path.Combine(_folder, "docs", "source.json"),
            $$"""{ "repository": "https://github.com/facioquo/stock-indicators-dotnet", "commit": "{{commit}}" }""");

        foreach ((string path, string text) in files)
        {
            string file = Path.Combine(_folder, path);
            new FileInfo(file).Directory?.Create();
            File.WriteAllText(file, text);
        }

        PackedContent? content = PackedContent.Find(_folder);
        Assert.IsNotNull(content);
        return content;
    }
}
