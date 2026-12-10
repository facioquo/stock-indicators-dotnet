// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

using System.Runtime.CompilerServices;

namespace Observables;

[TestClass]
public class FileSnapshotStoreTests
{
    private static readonly string Chain = new('a', 64);

    public TestContext TestContext { get; set; }

    private static string NewDirectory()
        => Path.Combine(Path.GetTempPath(), "fqhs-tests", Guid.NewGuid().ToString("N"));

    [TestMethod]
    public async Task SaveLoadDelete_RoundTrips()
    {
        string directory = NewDirectory();
        FileSnapshotStore store = new(directory);
        SnapshotKey key = new("AAPL:1m", Chain);

        (await store.LoadAsync(key, TestContext.CancellationToken).ConfigureAwait(true)).Should().BeNull("nothing is saved yet, not even the directory");

        await store.SaveAsync(key, new byte[] { 1, 2, 3 }, TestContext.CancellationToken).ConfigureAwait(true);
        await store.SaveAsync(key, new byte[] { 4, 5 }, TestContext.CancellationToken).ConfigureAwait(true);
        (await store.LoadAsync(key, TestContext.CancellationToken).ConfigureAwait(true)).Should().Equal(4, 5);

        Directory.GetFiles(directory).Should().ContainSingle().Which.Should().EndWith($".{Chain}.fqhs");

        await store.DeleteAsync(key, TestContext.CancellationToken).ConfigureAwait(true);
        await store.DeleteAsync(key, TestContext.CancellationToken).ConfigureAwait(true);
        (await store.LoadAsync(key, TestContext.CancellationToken).ConfigureAwait(true)).Should().BeNull();

        Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public async Task SaveAsync_StreamsDifferingInCaseOrPathCharacters_StayApart()
    {
        string directory = NewDirectory();
        FileSnapshotStore store = new(directory);
        string[] streams = ["spy", "SPY", "../SPY", "CON", "a/b:c*?"];

        for (int i = 0; i < streams.Length; i++)
        {
            await store.SaveAsync(new SnapshotKey(streams[i], Chain), new[] { (byte)i }, TestContext.CancellationToken).ConfigureAwait(true);
        }

        for (int i = 0; i < streams.Length; i++)
        {
            (await store.LoadAsync(new SnapshotKey(streams[i], Chain), TestContext.CancellationToken).ConfigureAwait(true)).Should().Equal((byte)i);
        }

        Directory.GetFiles(directory).Should().HaveCount(streams.Length);
        Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public async Task SaveAsync_Canceled_KeepsThePreviousRecordAndNoTemporaryFile()
    {
        string directory = NewDirectory();
        FileSnapshotStore store = new(directory);
        SnapshotKey key = new("QQQ", Chain);

        await store.SaveAsync(key, new byte[] { 7 }, TestContext.CancellationToken).ConfigureAwait(true);

        using CancellationTokenSource canceled = new();
        await canceled.CancelAsync().ConfigureAwait(true);

        Func<Task> save = async () => await store.SaveAsync(key, new byte[] { 8 }, canceled.Token).ConfigureAwait(true);
        await save.Should().ThrowAsync<OperationCanceledException>().ConfigureAwait(true);

        (await store.LoadAsync(key, TestContext.CancellationToken).ConfigureAwait(true)).Should().Equal(7);
        Directory.GetFiles(directory).Should().ContainSingle();
        Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public async Task Keys_NotAFingerprintOrNoStream_Throw()
    {
        FileSnapshotStore store = new(NewDirectory());

        Func<Task> upper = async () => await store.LoadAsync(new SnapshotKey("X", new string('A', 64)), TestContext.CancellationToken).ConfigureAwait(true);
        Func<Task> path = async () => await store.LoadAsync(new SnapshotKey("X", "../x"), TestContext.CancellationToken).ConfigureAwait(true);
        Func<Task> empty = async () => await store.LoadAsync(new SnapshotKey("", Chain), TestContext.CancellationToken).ConfigureAwait(true);

        await upper.Should().ThrowExactlyAsync<ArgumentException>().ConfigureAwait(true);
        await path.Should().ThrowExactlyAsync<ArgumentException>().ConfigureAwait(true);
        await empty.Should().ThrowExactlyAsync<ArgumentException>().ConfigureAwait(true);

        Action blank = static () => _ = new FileSnapshotStore(" ");
        blank.Should().ThrowExactly<ArgumentException>();
    }

    [TestMethod]
    public async Task Persistence_WithFiles_ResumesAChain()
    {
        string directory = NewDirectory();
        IReadOnlyList<Bar> bars = TestBase.Bars.Take(120).ToList();

        BarHub first = new();
        first.ToEmaHub(10);
        ChainPersistence persistence = await first.PersistAsync(new FileSnapshotStore(directory), "IWM", cancellationToken: TestContext.CancellationToken).ConfigureAwait(true);
        await using (persistence.ConfigureAwait(true))
        {
            first.Add(bars.ToList());
        }

        BarHub restarted = new();
        EmaHub ema = restarted.ToEmaHub(10);
        ChainPersistence resumed = await restarted.PersistAsync(new FileSnapshotStore(directory), "IWM", cancellationToken: TestContext.CancellationToken).ConfigureAwait(true);
        await using ConfiguredAsyncDisposable disposeResumed = resumed.ConfigureAwait(true);

        resumed.ResumeAfter.Should().Be(bars[^1].Timestamp);
        ema.Results.Should().HaveCount(120);
        Directory.Delete(directory, recursive: true);
    }
}
