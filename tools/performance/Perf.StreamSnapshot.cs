#pragma warning disable FQSI0001 // snapshot members are experimental

namespace Performance;

// STREAM CHAIN SNAPSHOTS

[ShortRunJob, WarmupCount(3), IterationCount(5)]
public class StreamSnapshot
{
    /// <summary>
    /// Cached bars in the measured chain.
    /// </summary>
    private const int Bars = 100_000;

    private static readonly IReadOnlyList<Bar> q = Data.GetRandom(Bars);

    private byte[] _chainSnapshot = [];
    private byte[] _barsSnapshot = [];
    private BarHub _chain = new();

    /* The chain matches the one measured for the persistence store: a bar hub with
     * six indicators. Restore runs into new, empty hubs, as a restarted process does,
     * so it includes rebuilding every subscribed hub from the restored bars. */

    private static BarHub Chain()
    {
        BarHub barHub = new(Bars);
        barHub.ToEmaHub(20);
        barHub.ToRsiHub(14).ToSmaHub(10);
        barHub.ToAdxHub(14);
        barHub.ToMacdHub();
        barHub.ToBollingerBandsHub(20, 2);
        return barHub;
    }

    [GlobalSetup]
    public void Setup()
    {
        _chain = Chain();
        _chain.Add(q);
        _chainSnapshot = _chain.CaptureSnapshot();

        BarHub bars = new(Bars);
        bars.Add(q);
        _barsSnapshot = bars.CaptureSnapshot();
    }

    // BENCHMARKS

    [Benchmark] public byte[] CaptureChain() => _chain.CaptureSnapshot();

    [Benchmark]
    public BarHub RestoreChain()
    {
        BarHub barHub = Chain();
        barHub.RestoreSnapshot(_chainSnapshot);
        return barHub;
    }

    [Benchmark]
    public BarHub RestoreBars()
    {
        BarHub barHub = new(Bars);
        barHub.RestoreSnapshot(_barsSnapshot);
        return barHub;
    }
}
