using System.Diagnostics.CodeAnalysis;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streams the values of two chain providers matched by timestamp, for two-series hubs to observe.
/// </summary>
/// <remarks>
/// <para>
/// The hub observes the source provider as its <c>Provider</c>, and the other provider
/// through a private observer that stages each value in this hub. A
/// <see cref="PairedValue"/> is emitted only once both sides hold its timestamp, so
/// values from different timestamps are never paired. A timestamp that only one side
/// holds produces no result; when the missing value arrives late, the usual rebuild
/// pairs it.
/// </para>
/// <para>
/// Both providers must be driven from one thread at a time, as they are when both
/// descend from one <see cref="BarHub"/>: a rebuild from either side replays the
/// source provider's cache.
/// </para>
/// </remarks>
internal sealed class PairHub
    : ChainHub<IReusable, PairedValue>, ITwoSeriesLink
{
    private readonly IChainProvider<IReusable> _other;
    private readonly OtherObserver _otherObserver;
    private readonly PairStager _stager;
    private readonly Lock _otherLock = new();
    private IDisposable? _otherSubscription;

    // both sides can hold several values at one timestamp (Renko bricks), which pair in arrival order
    private readonly bool _pairsInOrder;

    /// <summary>
    /// Initializes a new instance of the <see cref="PairHub"/> class.
    /// </summary>
    /// <param name="source">Provider of the source series.</param>
    /// <param name="other">Provider of the other series.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="other"/> is null.</exception>
    internal PairHub(
        IChainProvider<IReusable> source,
        IChainProvider<IReusable> other) : base(source)
    {
        ArgumentNullException.ThrowIfNull(other);

        _other = other;
        _stager = new PairStager(MaxCacheSize);
        _pairsInOrder = ProviderSharesTimestamps && other is IPruneSource { SharesTimestamps: true };
        _otherObserver = new OtherObserver(this);
        Name = "PAIR";

        // follow the other side first, then stage its history: an appended value that
        // arrives in between is staged twice, which Set makes idempotent; a correction
        // or removal in between is not repaired, so build the hub while the other
        // provider is not being driven from another thread
        _otherSubscription = other.Subscribe(_otherObserver);

        // the snapshot takes the other provider's lock, so take it before this hub's
        IReadOnlyList<IReusable> history = other.Snapshot();

        lock (CacheLock)
        {
            if (_pairsInOrder)
            {
                // Append is not idempotent, and the history holds what arrived since the subscription
                _stager.RemoveFrom(PairSide.Other, DateTime.MinValue);
            }

            foreach (IReusable item in history)
            {
                Stage(PairSide.Other, item);
            }
        }

        Reinitialize();
    }

    /// <summary>
    /// Builds a hub that observes a new pairing hub of two providers.
    /// </summary>
    /// <remarks>
    /// When <paramref name="create"/> throws, as a cache-size check can, the pairing hub
    /// is unsubscribed from both providers before the exception propagates.
    /// </remarks>
    /// <typeparam name="THub">Type of the observing hub.</typeparam>
    /// <param name="source">Provider of the source series.</param>
    /// <param name="other">Provider of the other series.</param>
    /// <param name="create">Builds the observing hub from the pairing hub.</param>
    /// <returns>The observing hub.</returns>
    internal static THub Build<THub>(
        IChainProvider<IReusable> source,
        IChainProvider<IReusable> other,
        Func<PairHub, THub> create)
    {
        PairHub pair = new(source, other);

        try
        {
            return create(pair);
        }
        catch
        {
            pair.Unsubscribe();
            throw;
        }
    }

    /// <inheritdoc/>
    public override void OnAdd(IReusable item, bool notify, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (CacheLock)
        {
            Stage(PairSide.Source, item);

            if (_pairsInOrder && notify)
            {
                _stager.Trim(PairSide.Source);
            }

            if (TryGetPair(PairSide.Source, item, out PairedValue? pair))
            {
                AppendCache(pair, notify);
            }
        }
    }

    /// <inheritdoc/>
    protected override (PairedValue result, int index)
        ToIndicator(IReusable item, int? indexHint)
        => throw new InvalidOperationException(); // not used: OnAdd pairs instead

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        // the replay re-stages the source side from the provider cache
        if (restoreIndex < 0)
        {
            _stager.RemoveFrom(PairSide.Source, DateTime.MinValue);
        }
        else
        {
            _stager.RemoveAfter(PairSide.Source, ProviderCache[restoreIndex].Timestamp);
        }
    }

    /// <inheritdoc/>
    private protected override void ReleaseLinkedProviders()
    {
        lock (_otherLock)
        {
            if (_otherObserver.IsSubscribed)
            {
                _other.Unsubscribe(_otherObserver);
            }

            _otherSubscription?.Dispose();
            _otherSubscription = null;
        }
    }

    /// <inheritdoc/>
    public bool IsWithin(object root)
        => ReferenceEquals(SnapshotRoot, root)
        && _other is ISnapshotLineage other
        && ReferenceEquals(other.SnapshotRoot, root);

    /// <inheritdoc/>
    /// <remarks>The other input's lineage stands in for its settings, so it must share this chain's root.</remarks>
    private protected override string? SnapshotIdentity
        => SnapshotRoot is object root
        && IsWithin(root)
        && ((ISnapshotLineage)_other).SnapshotLineage is string other
            ? $"PAIR({other})"
            : null;

    private void Stage(PairSide side, IReusable item)
    {
        if (_pairsInOrder)
        {
            _stager.Append(side, item.Timestamp, item.Value);
        }
        else
        {
            _stager.Set(side, item.Timestamp, item.Value);
        }
    }

    private bool TryGetPair(PairSide side, IReusable item, [NotNullWhen(true)] out PairedValue? pair)
        => _pairsInOrder
            ? _stager.TryGetNewestPair(side, out pair)
            : _stager.TryGetPair(item.Timestamp, out pair);

    /// <summary>
    /// Stages a value from the other provider and pairs it.
    /// </summary>
    /// <param name="item">The other provider's new value.</param>
    /// <param name="notify">Whether to notify this hub's observers.</param>
    private void OnOtherAdd(IReusable item, bool notify)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (CacheLock)
        {
            DateTime? last = _stager.Last(PairSide.Other);
            Stage(PairSide.Other, item);

            if (_pairsInOrder)
            {
                _stager.Trim(PairSide.Other);
            }

            if (last is null || item.Timestamp > last || (_pairsInOrder && item.Timestamp == last))
            {
                if (TryGetPair(PairSide.Other, item, out PairedValue? pair))
                {
                    AppendCache(pair, notify);
                }

                return;
            }

            // a correction or a late value re-pairs from its timestamp
            Rebuild(item.Timestamp);
        }
    }

    /// <summary>
    /// Re-stages the other provider's values from a timestamp, then re-pairs from it.
    /// </summary>
    /// <param name="fromTimestamp">First timestamp the other provider rebuilt.</param>
    private void OnOtherRebuild(DateTime fromTimestamp)
    {
        lock (CacheLock)
        {
            _stager.RemoveFrom(PairSide.Other, fromTimestamp);

            // runs inside the other provider's notification, which holds its lock
            IReadOnlyList<IReusable> results = _other.Results;
            int index = results.IndexGte(fromTimestamp);

            if (index >= 0)
            {
                for (int i = index; i < results.Count; i++)
                {
                    Stage(PairSide.Other, results[i]);
                }
            }

            Rebuild(fromTimestamp);
        }
    }

    /// <summary>
    /// Observes the other provider on behalf of a <see cref="PairHub"/>.
    /// </summary>
    /// <param name="hub">Hub that pairs the values.</param>
    private sealed class OtherObserver(PairHub hub) : IStreamObserver<IReusable>, ITwoSeriesLink
    {
        /// <inheritdoc/>
        public bool IsSubscribed => hub._other.HasSubscriber(this);

        /// <inheritdoc/>
        public void Unsubscribe() => hub.ReleaseLinkedProviders();

        /// <inheritdoc/>
        public void OnAdd(IReusable item, bool notify, int? indexHint)
            => hub.OnOtherAdd(item, notify);

        /// <inheritdoc/>
        public void OnRebuild(DateTime fromTimestamp)
            => hub.OnOtherRebuild(fromTimestamp);

        /// <inheritdoc/>
        /// <remarks>The staged values are bounded by the hub's cache size instead.</remarks>
        public void OnPrune(DateTime toTimestamp)
        {
            // no-op: keeping the staged values lets a later rebuild still pair them
        }

        /// <inheritdoc/>
        public bool IsWithin(object root) => hub.IsWithin(root);

        /// <inheritdoc/>
        public void OnError(Exception exception) => hub.OnError(exception);

        /// <inheritdoc/>
        public void OnCompleted() => hub.OnCompleted();
    }
}
