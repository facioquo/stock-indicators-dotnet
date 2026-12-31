namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for managing raw tick data.
/// </summary>
public class TradeTickHub
    : StreamHub<ITradeTick, ITradeTick>, IStreamObservable<ITradeTick>
{
    /// <summary>
    /// Absolute maximum cache size to prevent overflow.
    /// </summary>
    private const int absoluteMaxCacheSize = (int)(0.8 * int.MaxValue);

    /// <summary>
    /// Initializes a new instance of the <see cref="TradeTickHub"/> class without its own provider.
    /// </summary>
    /// <param name="maxCacheSize">Maximum in-memory cache size.</param>
    public TradeTickHub(int? maxCacheSize = null)
        : base(new BaseProvider<ITradeTick>(ValidateAndGetMaxCacheSize(maxCacheSize)))
            => Name = "TRADE-TICK-HUB";

    /// <summary>
    /// Validates and returns the max cache size.
    /// </summary>
    /// <param name="maxCacheSize">Maximum in-memory cache size.</param>
    /// <returns>Validated max cache size.</returns>
    /// <exception cref="ArgumentOutOfRangeException"></exception>
    private static int ValidateAndGetMaxCacheSize(int? maxCacheSize)
    {
        const int maxCacheSizeDefault = 100_000;

        if (maxCacheSize is (not null and <= 0) or > absoluteMaxCacheSize)
        {
            string message
                = $"'{nameof(maxCacheSize)}' must be greater than 0 and not over {absoluteMaxCacheSize}; was {maxCacheSize}.";

            throw new ArgumentOutOfRangeException(
                nameof(maxCacheSize), maxCacheSize, message);
        }

        return maxCacheSize ?? maxCacheSizeDefault;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TradeTickHub"/> class with a specified provider.
    /// </summary>
    /// <param name="provider">The tick provider.</param>
    public TradeTickHub(
        IStreamObservable<ITradeTick> provider)
        : base(provider ?? throw new ArgumentNullException(nameof(provider)))
    {
        Name = "TRADE-TICK-HUB";
        Reinitialize();
    }

    /// <inheritdoc/>
    protected override (ITradeTick result, int index)
        ToIndicator(ITradeTick item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        // append fast path: live feeds almost always deliver new ticks,
        // so skip the binary search when the item extends the timeline
        lock (CacheLock)
        {
            if (indexHint is null
                && (Cache.Count == 0 || item.Timestamp > Cache[^1].Timestamp))
            {
                return (item, Cache.Count);
            }

            int index = indexHint
                ?? Cache.IndexGte(item.Timestamp);

            return (item, index == -1 ? Cache.Count : index);
        }
    }

    /// <inheritdoc/>
    public override string ToString()
        => $"TICKS: {Cache.Count} items";

    /// <summary>
    /// Adds a tick. A root hub keeps every trade it notifies, in timestamp then
    /// arrival order, so a rebuild replays to each observer the trades it saw live.
    /// </summary>
    /// <remarks>
    /// At a timestamp the root already holds, a tick equal to a cached one is a
    /// duplicate and changes nothing, and a tick with the execution ID of a cached
    /// one corrects that trade and rebuilds observers. Any other tick is a new trade:
    /// it follows the trades already at its timestamp, and observers see it as an
    /// addition at the end of the timeline or as a rebuild from its timestamp before that.
    /// A trade older than every trade held is ignored when it falls in pruned history or
    /// the cache is full.
    /// </remarks>
    /// <inheritdoc/>
    public override void OnAdd(ITradeTick item, bool notify, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (CacheLock)
        {
            if (!IsRootHub)
            {
                // the provider appended another trade at its newest timestamp: follow it without a rebuild
                if (indexHint == Cache.Count && Cache.Count > 0 && item.Timestamp == Cache[^1].Timestamp)
                {
                    AppendWithoutRebuild(item, notify);
                    return;
                }

                base.OnAdd(item, notify, indexHint);
                return;
            }

            if (Cache.Count == 0 || item.Timestamp > Cache[^1].Timestamp)
            {
                AppendCache(item, notify);
                return;
            }

            // older than every trade held: its place in history is gone, or it would be pruned next
            if (item.Timestamp < Cache[0].Timestamp
                && (item.Timestamp <= PrunedThrough || Cache.Count >= MaxCacheSize))
            {
                return;
            }

            // scan the trades already at this timestamp; end stops just past them
            int end = Cache.IndexGte(item.Timestamp);

            while (end < Cache.Count && Cache[end].Timestamp == item.Timestamp)
            {
                ITradeTick cached = Cache[end];

                if (cached.Equals(item))
                {
                    // a repeat of the newest tick counts toward the overflow guard
                    if (end == Cache.Count - 1)
                    {
                        AppendCache(item, notify);
                    }

                    return;
                }

                if (!string.IsNullOrEmpty(item.ExecutionId)
                    && string.Equals(cached.ExecutionId, item.ExecutionId, StringComparison.Ordinal))
                {
                    // same execution ID: a correction of that trade
                    Cache[end] = item;

                    if (notify)
                    {
                        NotifyObserversOnRebuild(item.Timestamp);
                    }

                    return;
                }

                end++;
            }

            // another trade at the newest timestamp extends the live timeline
            if (end == Cache.Count)
            {
                AppendWithoutRebuild(item, notify);
                return;
            }

            // a late trade: insert after any trades at its timestamp, then rebuild observers
            Cache.Insert(end, item);

            if (notify)
            {
                NotifyObserversOnRebuild(item.Timestamp);
            }

            // observers hold the trade only once they rebuild, so the prune waits for them
            PruneCache(MaxCacheSize);
        }
    }

    /// <summary>
    /// Rebuilds the cache from a specific timestamp.
    /// For standalone TradeTickHub, preserves cache and notifies observers.
    /// </summary>
    /// <inheritdoc/>
    public override void Rebuild(DateTime fromTimestamp)
    {
        // for a root TradeTickHub (no external provider),
        // we cannot rebuild from an empty provider cache
        // instead, just notify observers to rebuild from this hub's cache
        if (IsRootHub)
        {
            // compute restore index from cache
            int gte = Cache.IndexGte(fromTimestamp);
            int restoreIndex = gte == -1
                ? Cache.Count - 1
                : gte - 1;

            // rollback internal state
            RollbackState(restoreIndex);

            // notify observers to rebuild from this hub
            NotifyObserversOnRebuild(fromTimestamp);
            return;
        }

        // standard rebuild for TradeTickHub with external provider
        base.Rebuild(fromTimestamp);
    }

    // the cache is a tick hub's only state; a subclass may hold more, so it does not inherit support
    private protected override string? SnapshotIdentity
        => GetType() == typeof(TradeTickHub) ? "TICKS" : null;

    // ticks are written as the built-in TradeTick, so a custom ITradeTick type comes back as a TradeTick with its values
    private protected override string SnapshotResultShape => SnapshotJson<TradeTick>.Shape;

    private protected override byte[] WriteSnapshotResults(ITradeTick[] results)
        => SnapshotItems.WriteTicks(results);

    private protected override ITradeTick[] ReadSnapshotResults(ReadOnlySpan<byte> items, int maxCount, string limit)
        => SnapshotItems.ReadTicks(items, maxCount, limit);

    // several trades often share a timestamp
    private protected override bool SharesTimestamps => true;

    /// <summary>
    /// Removes a cached tick at the supplied tick's timestamp, cascading the
    /// resulting rebuild to every dependent hub. This is a convenience over
    /// <see cref="StreamHub{TIn, TOut}.RemoveAt(int)"/> that locates the entry
    /// by timestamp.
    /// </summary>
    /// <remarks>
    /// A root hub keeps every trade at a timestamp, so among them this removes
    /// the tick equal to <paramref name="tick"/>, else the one with its execution
    /// ID, else the newest arrival. Use
    /// <see cref="StreamHub{TIn, TOut}.RemoveAt(int)"/> to target a specific
    /// positional entry.
    /// </remarks>
    /// <param name="tick">
    /// TradeTick whose <see cref="ISeries.Timestamp"/> identifies the cache entry
    /// to remove.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="tick"/> is null.</exception>
    /// <exception cref="ArgumentException">No cached tick matches the timestamp.</exception>
    /// <exception cref="InvalidOperationException">
    /// Called on a subscribed (non-root) hub. Remove from the root hub instead.
    /// </exception>
    public void Remove(ITradeTick tick)
    {
        ArgumentNullException.ThrowIfNull(tick);
        ThrowIfNotRootHub();

        // find-then-remove under one lock so the index can't shift in between
        lock (CacheLock)
        {
            // the first tick at the timestamp: a binary search for it could land anywhere in the run
            int start = Cache.IndexGte(tick.Timestamp);

            if (start < 0 || Cache[start].Timestamp != tick.Timestamp)
            {
                throw new ArgumentException(
                    $"No cached tick was found at timestamp {tick.Timestamp:O}.",
                    nameof(tick));
            }

            int newest = start;
            int sameId = -1;

            for (int i = start; i < Cache.Count && Cache[i].Timestamp == tick.Timestamp; i++)
            {
                if (Cache[i].Equals(tick))
                {
                    RemoveAtCore(i);
                    return;
                }

                if (sameId < 0
                    && !string.IsNullOrEmpty(tick.ExecutionId)
                    && string.Equals(Cache[i].ExecutionId, tick.ExecutionId, StringComparison.Ordinal))
                {
                    sameId = i;
                }

                newest = i;
            }

            RemoveAtCore(sameId >= 0 ? sameId : newest);
        }
    }
}
