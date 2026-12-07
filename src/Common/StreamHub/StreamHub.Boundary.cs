namespace FacioQuo.Stock.Indicators;

// STREAM HUB (PRUNE BOUNDARY)

public abstract partial class StreamHub<TIn, TOut> : IPruneSource
{
    private BoundaryRing<TIn>? _prunedInputs;
    private BoundaryRing<TOut>? _prunedResults;
    private int _boundaryDepth;

    /// <inheritdoc/>
    int IPruneSource.PruningCount => _pruningCount;

    /// <summary>
    /// Number of cache items the prune being notified is about to remove; 0 outside a prune.
    /// </summary>
    private int _pruningCount;

    /// <summary>
    /// Gets the number of provider items pruned below <c>ProviderCache[0]</c>
    /// since this hub subscribed.
    /// </summary>
    /// <remarks>
    /// Adding it to a <see cref="ProviderCache"/> index gives the item's position
    /// in the timeline this hub has seen, so a warmup test such as
    /// <c>i &gt;= LookbackPeriods - 1</c> still holds after the head is pruned.
    /// </remarks>
    private protected long ProviderPrunedCount { get; private set; }

    /// <summary>
    /// Keeps the newest <paramref name="depth"/> pruned provider items and
    /// results, so a rollback to the head of the cache can read the history
    /// before it through <see cref="ProviderAt"/> and <see cref="ResultAt"/>.
    /// </summary>
    /// <remarks>
    /// Call from the constructor, before <see cref="Reinitialize"/>. Use the
    /// deepest look back the hub's <see cref="ToIndicator"/> reads: 1 for a hub
    /// that reads only the prior item, the lookback for a windowed one.
    /// </remarks>
    /// <param name="depth">Pruned items to keep, at least 1.</param>
    private protected void KeepPruneBoundary(int depth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);
        _boundaryDepth = Math.Max(_boundaryDepth, depth);
    }

    /// <summary>
    /// Gets the provider item at <paramref name="index"/>, reaching into the
    /// kept prune boundary for a negative index.
    /// </summary>
    /// <param name="index">
    /// <see cref="ProviderCache"/> index, or -1 for the newest pruned item, -2 for the one before it.
    /// </param>
    /// <returns>The provider item.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Neither the cache nor the boundary holds it.</exception>
    private protected TIn ProviderAt(int index)
        => index >= 0
            ? ProviderCache[index]
            : (_prunedInputs ?? throw NoBoundary(index)).FromEnd(-index);

    /// <summary>
    /// Gets this hub's result at <paramref name="index"/>, reaching into the
    /// kept prune boundary for a negative index.
    /// </summary>
    /// <param name="index">
    /// <see cref="Cache"/> index, or -1 for the newest pruned result, -2 for the one before it.
    /// </param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Neither the cache nor the boundary holds it.</exception>
    private protected TOut ResultAt(int index)
        => index >= 0
            ? Cache[index]
            : (_prunedResults ?? throw NoBoundary(index)).FromEnd(-index);

    /// <summary>
    /// Gets a value indicating whether <see cref="ProviderAt"/> holds an item at <paramref name="index"/>.
    /// </summary>
    /// <param name="index">Index, negative into the boundary.</param>
    /// <returns><see langword="true"/> when the item is available.</returns>
    private protected bool HasProviderAt(int index)
        => index < ProviderCache.Count
        && (index >= 0 || -index <= (_prunedInputs?.Count ?? 0));

    /// <summary>
    /// Gets a value indicating whether <see cref="ResultAt"/> holds a result at <paramref name="index"/>.
    /// </summary>
    /// <param name="index">Index, negative into the boundary.</param>
    /// <returns><see langword="true"/> when the result is available.</returns>
    private protected bool HasResultAt(int index)
        => index < Cache.Count
        && (index >= 0 || -index <= (_prunedResults?.Count ?? 0));

    /// <summary>
    /// Gets the earliest index at or after <paramref name="index"/> that
    /// <see cref="ProviderAt"/> holds, so a window refill can start a lookback
    /// back and reach into the kept prune boundary.
    /// </summary>
    /// <param name="index"><see cref="ProviderCache"/> index, negative into the boundary.</param>
    /// <returns>The index, raised to the oldest item held.</returns>
    private protected int FirstProviderAt(int index)
        => Math.Max(index, -(_prunedInputs?.Count ?? 0));

    /// <summary>
    /// Gets the kept pruned provider items followed by <see cref="ProviderCache"/>,
    /// as one list, so a helper that reads a window by index can reach across the
    /// cache head. Pass it <see cref="ProviderHistoryIndex"/> of a cache index.
    /// </summary>
    private protected IReadOnlyList<TIn> ProviderHistory
        => _providerHistory ??= new ProviderHistoryView(this);

    /// <summary>
    /// Converts a <see cref="ProviderCache"/> index to its <see cref="ProviderHistory"/> index.
    /// </summary>
    /// <param name="index"><see cref="ProviderCache"/> index.</param>
    /// <returns>The same item's index in <see cref="ProviderHistory"/>.</returns>
    private protected int ProviderHistoryIndex(int index) => index + (_prunedInputs?.Count ?? 0);

    private ProviderHistoryView? _providerHistory;

    /// <summary>
    /// Folds provider items into state the hub keeps for the prune boundary,
    /// just before they leave <see cref="ProviderCache"/>.
    /// </summary>
    /// <remarks>
    /// <c>ProviderCache[0..providerCount - 1]</c> are the departing items, in
    /// order, and this hub's own cache has not been pruned yet. A hub whose
    /// <see cref="RollbackState"/> replays from the start of the cache keeps a
    /// copy of its state advanced through these items, and replays from that
    /// copy instead of from its initial state.
    /// </remarks>
    /// <param name="providerCount">Number of provider items about to be pruned.</param>
    private protected virtual void AdvanceBoundary(int providerCount)
    {
        // no-op by default: most hubs keep no state beyond their caches
    }

    /// <summary>
    /// Records what a prune is about to discard, while both caches still hold it.
    /// The caller holds <see cref="CacheLock"/>.
    /// </summary>
    /// <param name="providerCount">Provider items about to be pruned.</param>
    /// <param name="resultCount">Results about to be pruned from this hub's cache.</param>
    private void CapturePruneBoundary(int providerCount, int resultCount)
    {
        if (providerCount > 0)
        {
            AdvanceBoundary(providerCount);
            ProviderPrunedCount += providerCount;
        }

        if (_boundaryDepth == 0)
        {
            return;
        }

        if (providerCount > 0)
        {
            _prunedInputs ??= new BoundaryRing<TIn>(_boundaryDepth);
            for (int i = Math.Max(0, providerCount - _boundaryDepth); i < providerCount; i++)
            {
                _prunedInputs.Add(ProviderCache[i]);
            }
        }

        if (resultCount > 0)
        {
            _prunedResults ??= new BoundaryRing<TOut>(_boundaryDepth);
            for (int i = Math.Max(0, resultCount - _boundaryDepth); i < resultCount; i++)
            {
                _prunedResults.Add(Cache[i]);
            }
        }
    }

    /// <summary>
    /// Counts the provider items the prune being notified removes.
    /// </summary>
    /// <remarks>
    /// A provider that is a stream hub says how many it removes, which is none
    /// for a hub that keeps its cache when its own provider prunes (Renko).
    /// Any other provider is taken to remove every item through the timestamp.
    /// </remarks>
    /// <param name="toTimestamp">Timestamp of the last item being pruned.</param>
    /// <returns>Number of leading provider items the prune removes.</returns>
    private int CountProviderPruned(DateTime toTimestamp)
    {
        if (Provider is IPruneSource source)
        {
            return source.PruningCount;
        }

        // a prune takes a few items off the front, so a forward scan is shortest
        int count = 0;
        while (count < ProviderCache.Count && ProviderCache[count].Timestamp <= toTimestamp)
        {
            count++;
        }

        return count;
    }

    /// <summary>
    /// Notifies observers of a prune that will remove <paramref name="count"/>
    /// items from this hub's cache, while the cache still holds them.
    /// </summary>
    /// <param name="toTimestamp">Timestamp of the last item being pruned.</param>
    /// <param name="count">Items the prune removes from this hub's cache.</param>
    private void NotifyObserversOnPrune(DateTime toTimestamp, int count)
    {
        _pruningCount = count;

        try
        {
            NotifyObserversOnPrune(toTimestamp);
        }
        finally
        {
            _pruningCount = 0;
        }
    }

    /// <summary>
    /// Read-only view of the kept pruned provider items followed by the provider cache.
    /// </summary>
    /// <param name="hub">Hub whose boundary and provider cache the view reads.</param>
    private sealed class ProviderHistoryView(StreamHub<TIn, TOut> hub) : IReadOnlyList<TIn>
    {
        private int Kept => hub._prunedInputs?.Count ?? 0;

        public int Count => Kept + hub.ProviderCache.Count;

        public TIn this[int index] => hub.ProviderAt(index - Kept);

        public IEnumerator<TIn> GetEnumerator()
        {
            int count = Count;
            for (int i = 0; i < count; i++)
            {
                yield return this[i];
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static ArgumentOutOfRangeException NoBoundary(int index)
        => new(nameof(index), index, "No pruned items are kept before the cache head.");
}

/// <summary>
/// A provider that says how many cache items its current prune removes.
/// </summary>
internal interface IPruneSource
{
    /// <summary>
    /// Gets the number of cache items the prune being notified removes, or 0 outside a prune.
    /// </summary>
    int PruningCount { get; }
}
