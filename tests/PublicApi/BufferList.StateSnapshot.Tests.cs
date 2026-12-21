using System.Diagnostics.CodeAnalysis;
using System.Reflection;

// the buffer list snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0002

namespace Behavioral;

[TestClass]
public class BufferListStateSnapshotTests : TestBase
{
    [TestMethod]
    public void RestoreSnapshot_PersistedList_ResumesWithSeriesParity()
    {
        // a snapshot persisted as text, as a caller might keep it in a database or a file
        EmaList source = new(20) { Bars.Take(100).ToList() };
        string stored = Convert.ToBase64String(source.CaptureSnapshot());

        EmaList restored = new(20);
        restored.RestoreSnapshot(Convert.FromBase64String(stored));
        restored.Add(Bars.Skip(100).ToList());

        restored.Should().Equal(Bars.ToEma(20));
    }

    [TestMethod]
    public void CaptureSnapshot_UnsupportedList_ThrowsNotSupportedException()
    {
        // a list of an app's own, which has no snapshot support
        PlainList plain = new();

        plain.SupportsSnapshots.Should().BeFalse();

        Action capture = () => plain.CaptureSnapshot();

        capture.Should().ThrowExactly<NotSupportedException>().WithMessage("*PLAIN*");
    }

    [TestMethod]
    [DataRow("SupportsSnapshots")]
    [DataRow("CaptureSnapshot")]
    [DataRow("RestoreSnapshot")]
    public void SnapshotMember_IsExperimental_WithTheDocumentedDiagnosticAndPage(string member)
    {
        // the buffer page tells callers these members are experimental, under this id and link
        ExperimentalAttribute experimental = typeof(BufferList<>).GetMember(member).Single()
            .GetCustomAttribute<ExperimentalAttribute>();

        experimental.Should().NotBeNull();
        experimental.DiagnosticId.Should().Be("FQSI0002");
        experimental.UrlFormat.Should().Be("https://dotnet.stockindicators.dev/guide/styles/buffer#persist-and-restore");
    }

    private sealed class PlainList : BufferList<EmaResult>
    {
        public PlainList() => Name = "PLAIN";
    }
}
