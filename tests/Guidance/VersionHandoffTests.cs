using System.Runtime.CompilerServices;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

[TestClass]
public sealed class VersionHandoffTests : IDisposable
{
    public TestContext TestContext { get; set; } = null!;

    private readonly Workspace _workspace = new();

    [TestMethod]
    public void Target_ReleasedServerForAnotherVersion_IsThatVersion()
    {
        _workspace.AddProject("App", "3.0.4");

        Assert.AreEqual("3.0.4", VersionHandoff.Target(_workspace.Root, "3.1.0", released: true, [], noHandoff: null));
    }

    [TestMethod]
    public void Target_ReleasedServerForItsOwnVersion_IsNone()
    {
        _workspace.AddProject("App", "3.1.0");

        Assert.IsNull(VersionHandoff.Target(_workspace.Root, "3.1.0", released: true, [], noHandoff: null));
    }

    [TestMethod]
    public void Target_ServerBuiltFromSource_IsNone()
    {
        _workspace.AddProject("App", "3.0.4");

        Assert.IsNull(VersionHandoff.Target(_workspace.Root, "3.1.0", released: false, [], noHandoff: null));
    }

    [TestMethod]
    [DataRow(new[] { VersionHandoff.NoHandoffArgument }, null)]
    [DataRow(new string[0], "1")]
    public void Target_HandoffTurnedOff_IsNone(string[] args, string? noHandoff)
    {
        _workspace.AddProject("App", "3.0.4");

        Assert.IsNull(VersionHandoff.Target(_workspace.Root, "3.1.0", released: true, args, noHandoff));
    }

    [TestMethod]
    public void Target_ProjectsOnSeveralVersions_IsNone()
    {
        _workspace.AddProject("Old", "3.0.4");
        _workspace.AddProject("New", "3.1.0");

        Assert.IsNull(VersionHandoff.Target(_workspace.Root, "3.2.0", released: true, [], noHandoff: null));
    }

    [TestMethod]
    public void Target_NoProject_IsNone() =>
        Assert.IsNull(VersionHandoff.Target(_workspace.Root, "3.1.0", released: true, [], noHandoff: null));

    [TestMethod]
    public void Target_VersionThatIsNotANuGetVersion_IsNone()
    {
        _workspace.AddProject("App", "3.0.4 --source evil");

        Assert.IsNull(VersionHandoff.Target(_workspace.Root, "3.1.0", released: true, [], noHandoff: null));
    }

    [TestMethod]
    public async Task RunAsync_ServerNotReadyInTime_AnswersHereWithoutReadingInput()
    {
        MemoryStream input = new("""{"jsonrpc":"2.0","id":1,"method":"ping"}"""u8.ToArray());
        await using ConfiguredAsyncDisposable disposeInput = input.ConfigureAwait(false);
        MemoryStream output = new();
        await using ConfiguredAsyncDisposable disposeOutput = output.ConfigureAwait(false);
        StringWriter log = new();
        await using ConfiguredAsyncDisposable disposeLog = log.ConfigureAwait(false);

        int? exitCode = await VersionHandoff.RunAsync("0.0.0-none", TimeSpan.Zero, input, output, log, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.IsNull(exitCode);
        Assert.AreEqual(0, input.Position);
        Assert.AreEqual(0, output.Length);
        Assert.Contains("Serving here", log.ToString(), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task RunAsync_CancelledDuringReadyWait_ThrowsWithoutServingHere()
    {
        MemoryStream input = new();
        await using ConfiguredAsyncDisposable disposeInput = input.ConfigureAwait(false);
        MemoryStream output = new();
        await using ConfiguredAsyncDisposable disposeOutput = output.ConfigureAwait(false);
        StringWriter log = new();
        await using ConfiguredAsyncDisposable disposeLog = log.ConfigureAwait(false);
        using CancellationTokenSource stop = new();
        await stop.CancelAsync().ConfigureAwait(false);

        await Assert.ThrowsAsync<OperationCanceledException>(() => VersionHandoff.RunAsync("0.0.0-none", TimeSpan.FromMinutes(2), input, output, log, stop.Token)).ConfigureAwait(false);

        Assert.DoesNotContain("Serving here", log.ToString(), StringComparison.Ordinal);
    }

    public void Dispose() => _workspace.Dispose();
}
