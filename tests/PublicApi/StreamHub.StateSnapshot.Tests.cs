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
        EmaHub sourceEma = source.ToEmaHub(20);
        RsiHub sourceRsi = source.ToRsiHub(14);
        source.Add(bars.Take(120).ToList());

        string barStored = Persist(source.CaptureSnapshot());
        string emaStored = Persist(sourceEma.CaptureSnapshot());
        string rsiStored = Persist(sourceRsi.CaptureSnapshot());

        BarHub barHub = new();
        EmaHub ema = barHub.ToEmaHub(20);
        RsiHub rsi = barHub.ToRsiHub(14);

        // restore from the root hub outward
        barHub.RestoreSnapshot(Load(barStored));
        ema.RestoreSnapshot(Load(emaStored));
        rsi.RestoreSnapshot(Load(rsiStored));

        barHub.Add(bars.Skip(120).ToList());

        ema.Results.IsExactly(bars.ToEma(20));
        rsi.Results.IsExactly(bars.ToRsi(14));
    }

    [TestMethod]
    public void RestoreSnapshot_PersistedWithOtherFormatVersion_ThrowsInvalidDataException()
    {
        BarHub source = new();
        EmaHub sourceEma = source.ToEmaHub(20);
        source.Add(Bars.Take(60).ToList());

        // the format version is the byte after the four-byte magic
        byte[] snapshot = sourceEma.CaptureSnapshot();
        snapshot[4]++;
        string stored = Persist(snapshot);

        BarHub barHub = new();
        EmaHub ema = barHub.ToEmaHub(20);
        barHub.Add(Bars.Take(60).ToList());
        EmaResult[] before = [.. ema.Results];

        Action restore = () => ema.RestoreSnapshot(Load(stored));

        restore.Should().ThrowExactly<InvalidDataException>();
        ema.Results.Should().Equal(before);
    }

    [TestMethod]
    public void RestoreSnapshot_IntoDifferentlyChainedHub_ThrowsInvalidDataException()
    {
        BarHub source = new();
        EmaHub sourceEma = source.ToEmaHub(20);
        source.Add(Bars.Take(60).ToList());
        string stored = Persist(sourceEma.CaptureSnapshot());

        // EMA(20) of RSI(14) caches a result for every bar, as EMA(20) of the closes does
        BarHub barHub = new();
        EmaHub ema = barHub.ToRsiHub(14).ToEmaHub(20);
        barHub.Add(Bars.Take(60).ToList());

        Action restore = () => ema.RestoreSnapshot(Load(stored));

        restore.Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [DataRow("SupportsSnapshots")]
    [DataRow("CaptureSnapshot")]
    [DataRow("RestoreSnapshot")]
    public void SnapshotMember_IsExperimental_WithTheDocumentedDiagnosticAndPage(string member)
    {
        // the persistence page tells callers these members are experimental, under this id and link
        ExperimentalAttribute experimental = typeof(StreamHub<,>).GetMember(member).Single()
            .GetCustomAttribute<ExperimentalAttribute>();

        experimental.Should().NotBeNull();
        experimental.DiagnosticId.Should().Be("FQSI0001");
        experimental.UrlFormat.Should().Be("https://dotnet.stockindicators.dev/guide/styles/stream/persistence");
    }

    [TestMethod]
    public void CaptureSnapshot_UnsupportedHub_ThrowsNotSupportedException()
    {
        BarHub barHub = new();
        WmaHub wma = barHub.ToWmaHub(20);
        barHub.Add(Bars.Take(50).ToList());

        wma.SupportsSnapshots.Should().BeFalse();

        Action capture = () => wma.CaptureSnapshot();

        capture.Should().ThrowExactly<NotSupportedException>();
    }
}
