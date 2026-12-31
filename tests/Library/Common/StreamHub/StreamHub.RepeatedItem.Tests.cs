namespace Observables;

/// <summary>
/// An item equal to one the root hub already holds changes nothing: a full hub keeps its oldest item,
/// and observers are not told to rebuild.
/// </summary>
[TestClass]
public class RepeatedItem : TestBase
{
    private const int CacheSize = 5;

    private static readonly DateTime Start = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void BarHub_RepeatedCorrectionOfTheNewestBar_ChangesNothing()
    {
        BarHub hub = FullBarHub();
        Bar corrected = BarAt(CacheSize - 1, 2m);
        hub.Add(corrected);

        AssertRepeatsChangeNothing(hub, corrected);
        hub.Results[^1].Should().Be(corrected);
    }

    [TestMethod]
    public void BarHub_RepeatedOlderBars_ChangeNothing()
    {
        BarHub hub = FullBarHub();

        // a source that sends its latest bars again on every poll
        AssertRepeatsChangeNothing(hub, [.. hub.Results]);
    }

    [TestMethod]
    public void TradeTickHub_RepeatedCorrectionOfTheNewestTrade_ChangesNothing()
    {
        TradeTickHub hub = FullTradeTickHub();
        TradeTick corrected = TradeAt(CacheSize - 1, 2m);
        hub.Add(corrected);

        AssertRepeatsChangeNothing(hub, corrected);
        hub.Results[^1].Should().Be(corrected);
    }

    [TestMethod]
    public void TradeTickHub_RepeatedOlderTrades_ChangeNothing()
    {
        TradeTickHub hub = FullTradeTickHub();
        AssertRepeatsChangeNothing(hub, [.. hub.Results]);
    }

    [TestMethod]
    public void BarHub_RepeatsInARow_FaultPastTheLimit()
        => AssertFaultsOnlyInARow(FullBarHub(), BarAt(CacheSize - 1, 2m));

    [TestMethod]
    public void TradeTickHub_RepeatsInARow_FaultPastTheLimit()
        => AssertFaultsOnlyInARow(FullTradeTickHub(), TradeAt(CacheSize - 1, 2m));

    private static void AssertFaultsOnlyInARow<T>(StreamHub<T, T> hub, T correctedNewest)
        where T : ISeries
    {
        T older = hub.Results[0];
        T newest = hub.Results[^1];

        // each repeat follows a different item, so none is in a row
        for (int i = 0; i < 150; i++)
        {
            hub.Add(older);
            hub.Add(newest);
        }

        // repeating the corrected item starts a new run
        AddTimes(hub, newest, 100);
        AddTimes(hub, correctedNewest, 100);
        hub.IsFaulted.Should().BeFalse();

        FluentActions.Invoking(() => AddTimes(hub, older, 102)).Should().ThrowExactly<OverflowException>();
        hub.IsFaulted.Should().BeTrue();
    }

    private static void AssertRepeatsChangeNothing<T>(StreamHub<T, T> hub, params T[] repeats)
        where T : ISeries
    {
        List<T> held = [.. hub.Results];
        held.Should().HaveCount(CacheSize);

        CountingObserver<T> observer = new();
        hub.Subscribe(observer);

        // the second pass repeats the newest item after an older one
        foreach (T item in repeats.Concat(repeats))
        {
            hub.Add(item);
        }

        hub.Results.Should().Equal(held);
        observer.Notifications.Should().Be(0);
    }

    private static void AddTimes<T>(StreamHub<T, T> hub, T item, int times)
        where T : ISeries
    {
        for (int i = 0; i < times; i++)
        {
            hub.Add(item);
        }
    }

    private static BarHub FullBarHub()
    {
        BarHub hub = new(CacheSize);
        hub.Add(Enumerable.Range(0, CacheSize).Select(static i => (IBar)BarAt(i, 1m)));
        return hub;
    }

    private static TradeTickHub FullTradeTickHub()
    {
        TradeTickHub hub = new(CacheSize);
        hub.Add(Enumerable.Range(0, CacheSize).Select(static i => (ITradeTick)TradeAt(i, 1m)));
        return hub;
    }

    private static Bar BarAt(int minute, decimal price)
        => new(Start.AddMinutes(minute), price, price, price, price, 1m);

    private static TradeTick TradeAt(int minute, decimal price)
        => new(Start.AddMinutes(minute), price, 1m, $"E{minute}");

    private sealed class CountingObserver<T> : IStreamObserver<T>
        where T : ISeries
    {
        public int Notifications { get; private set; }

        public bool IsSubscribed => true;

        public void OnAdd(T item, bool notify, int? indexHint) => Notifications++;

        public void OnRebuild(DateTime fromTimestamp) => Notifications++;

        public void OnPrune(DateTime toTimestamp) => Notifications++;

        public void OnError(Exception exception) => Notifications++;

        public void OnCompleted()
        {
            // nothing to release
        }

        public void Unsubscribe()
        {
            // subscribed for the test's lifetime
        }
    }
}
