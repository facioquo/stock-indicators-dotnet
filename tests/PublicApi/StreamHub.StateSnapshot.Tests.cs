using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Test.Tools;

// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Behavioral;

[TestClass]
public class StateSnapshotTests : TestBase
{
    // a snapshot persisted as text, as a caller might keep it in a database or a file
    private static string Persist(byte[] snapshot) => Convert.ToBase64String(snapshot);

    private static byte[] Load(string stored) => Convert.FromBase64String(stored);

    [TestMethod]
    public void RestoreSnapshot_PersistedChain_ResumesWithSeriesParity()
    {
        IReadOnlyList<Bar> bars = Bars.Take(200).ToList();

        BarHub source = new();
        source.ToEmaHub(20);
        source.ToRsiHub(14).ToSmaHub(5);
        source.Add(bars.Take(120).ToList());

        // one snapshot from the bar hub holds the whole chain
        string stored = Persist(source.CaptureSnapshot());

        BarHub barHub = new();
        EmaHub ema = barHub.ToEmaHub(20);
        SmaHub smaOfRsi = barHub.ToRsiHub(14).ToSmaHub(5);
        barHub.RestoreSnapshot(Load(stored));

        barHub.Add(bars.Skip(120).ToList());

        ema.Results.IsExactly(bars.ToEma(20));
        smaOfRsi.Results.IsExactly(bars.ToRsi(14).ToSma(5));
    }

    [TestMethod]
    public void RestoreSnapshot_PersistedWithOtherFormatVersion_ThrowsInvalidDataException()
    {
        BarHub source = new();
        source.ToEmaHub(20);
        source.Add(Bars.Take(60).ToList());

        // the format version is the byte after the four-byte magic
        byte[] snapshot = source.CaptureSnapshot();
        snapshot[4]++;
        string stored = Persist(snapshot);

        BarHub barHub = new();
        EmaHub ema = barHub.ToEmaHub(20);
        barHub.Add(Bars.Take(60).ToList());
        EmaResult[] before = [.. ema.Results];

        Action restore = () => barHub.RestoreSnapshot(Load(stored));

        restore.Should().ThrowExactly<InvalidDataException>();
        ema.Results.Should().Equal(before);
    }

    [TestMethod]
    public void RestoreSnapshot_IntoDifferentlyBuiltChain_ThrowsInvalidDataException()
    {
        BarHub source = new();
        source.ToEmaHub(20);
        source.Add(Bars.Take(60).ToList());
        string stored = Persist(source.CaptureSnapshot());

        // EMA(20) of RSI(14) caches a result for every bar, as EMA(20) of the closes does
        BarHub barHub = new();
        EmaHub ema = barHub.ToRsiHub(14).ToEmaHub(20);
        barHub.Add(Bars.Take(60).ToList());
        EmaResult[] before = [.. ema.Results];

        Action restore = () => barHub.RestoreSnapshot(Load(stored));

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*does not match the chain*");
        ema.Results.Should().Equal(before);
    }

    [TestMethod]
    [DataRow("SupportsSnapshots")]
    [DataRow("CaptureSnapshot")]
    [DataRow("RestoreSnapshot")]
    [DataRow("PersistAsync")]
    public void SnapshotMember_IsExperimental_WithTheDocumentedDiagnosticAndPage(string member)
    {
        // the persistence page tells callers these members are experimental, under this id and link
        ExperimentalAttribute? experimental = typeof(StreamHub<,>).GetMember(member).Single()
            .GetCustomAttribute<ExperimentalAttribute>();

        experimental.Should().NotBeNull();
        experimental.DiagnosticId.Should().Be("FQSI0001");
        experimental.UrlFormat.Should().Be("https://dotnet.stockindicators.dev/guide/styles/stream/persistence");
    }

    [TestMethod]
    [DataRow(typeof(ChainPersistence))]
    [DataRow(typeof(ChainPersistenceOptions))]
    [DataRow(typeof(ISnapshotStore))]
    [DataRow(typeof(FileSnapshotStore))]
    public void PersistenceType_IsExperimental_WithTheDocumentedDiagnosticAndPage(Type type)
    {
        ExperimentalAttribute? experimental = type.GetCustomAttribute<ExperimentalAttribute>();

        experimental.Should().NotBeNull();
        experimental.DiagnosticId.Should().Be("FQSI0001");
        experimental.UrlFormat.Should().Be("https://dotnet.stockindicators.dev/guide/styles/stream/persistence");
    }

    [TestMethod]
    public void CaptureSnapshot_ChainWithUnsupportedHub_ThrowsNotSupportedException()
    {
        // a chain that could not be restored is never written
        BarHub barHub = new();
        barHub.ToEmaHub(20);
        _ = new PassThroughHub(barHub);
        barHub.Add(Bars.Take(50).ToList());

        barHub.SupportsSnapshots.Should().BeFalse();

        Action capture = () => barHub.CaptureSnapshot();

        capture.Should().ThrowExactly<NotSupportedException>().WithMessage("*no snapshot support*");
    }

    // an app's own hub, which has no snapshot identity
    private sealed class PassThroughHub : ChainHub<IReusable, TimeValue>
    {
        public PassThroughHub(IChainProvider<IReusable> provider) : base(provider) => Reinitialize();

        // the base always passes the item's index
        protected override (TimeValue result, int index) ToIndicator(IReusable item, int? indexHint)
            => (new TimeValue(item.Timestamp, item.Value), indexHint ?? (ProviderCache.Count - 1));
    }
}
