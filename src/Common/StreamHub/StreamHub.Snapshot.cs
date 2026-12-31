using System.Diagnostics.CodeAnalysis;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Gives a hub's identity, after the identities of the hubs it is chained after.
/// </summary>
internal interface ISnapshotLineage
{
    /// <summary>
    /// Gets the identities from the root hub to this one, separated by <c>/</c>,
    /// or <c>null</c> when this hub or one before it has no snapshot identity.
    /// </summary>
    string? SnapshotLineage { get; }

    /// <summary>
    /// Gets the root hub this one is chained after, or <c>null</c> when a provider before it is not a hub.
    /// </summary>
    object? SnapshotRoot { get; }

    /// <summary>
    /// Gets the counter of changes to the chain this hub belongs to, which hubs chained after it share.
    /// </summary>
    RevisionCounter Revision { get; }
}

/// <summary>
/// A hub inside a chain snapshot: it writes its own record and restores from one.
/// </summary>
internal interface IChainSnapshotNode : ISnapshotLineage
{
    /// <summary>
    /// Gets this hub's display name, for errors that list hubs.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets everything subscribed to this one: hubs, the other side of a paired hub, and other observers.
    /// The caller holds this hub's lock.
    /// </summary>
    IEnumerable<object> SnapshotSubscribers { get; }

    /// <summary>
    /// Copies this hub's prune boundary under its lock.
    /// </summary>
    /// <returns>Encodes the copy, outside any lock.</returns>
    Func<byte[]> CopySnapshotRecord();

    /// <summary>
    /// Decodes and checks a record written by <see cref="CopySnapshotRecord"/>, changing nothing.
    /// </summary>
    /// <param name="record">Encoded record.</param>
    /// <returns>The decoded record.</returns>
    /// <exception cref="InvalidDataException">The record does not fit this hub.</exception>
    PreparedSnapshotRecord PrepareSnapshotRecord(ReadOnlySpan<byte> record);

    /// <summary>
    /// Gets the hub this one is subscribed to.
    /// </summary>
    object SnapshotProvider { get; }

    /// <summary>
    /// Gets a value indicating whether this hub can prune further than its provider.
    /// </summary>
    bool CanOutgrowProvider { get; }
}

/// <summary>
/// A snapshot record decoded for one hub, before anything changes.
/// </summary>
/// <param name="Apply">Applies the record.</param>
/// <param name="PrunedThrough">Latest timestamp the hub had pruned, if any.</param>
/// <param name="NewestInput">Timestamp of the newest pruned provider item the hub kept, if any.</param>
/// <param name="NewestResult">Timestamp of the newest pruned result the hub kept, if any.</param>
/// <param name="OldestLeading">Timestamp of the oldest result from before its provider's cache, if any.</param>
/// <param name="NewestLeading">Timestamp of the newest result from before its provider's cache, if any.</param>
internal sealed record PreparedSnapshotRecord(
    Action Apply,
    DateTime? PrunedThrough,
    DateTime? NewestInput,
    DateTime? NewestResult,
    DateTime? OldestLeading,
    DateTime? NewestLeading);

/// <summary>
/// Marks the pairing behind a two-series hub, on either of its inputs. A chain captures one only
/// when both inputs descend from its root: a snapshot of one chain cannot restore a hub that also
/// reads another.
/// </summary>
internal interface ITwoSeriesLink
{
    /// <summary>
    /// Gets a value indicating whether both inputs descend from a root hub.
    /// </summary>
    /// <param name="root">The root hub.</param>
    /// <returns><c>true</c> when both inputs descend from <paramref name="root"/>.</returns>
    bool IsWithin(object root);
}

/// <summary>
/// Names shared by the snapshot members.
/// </summary>
internal static class SnapshotApi
{
    /// <summary>
    /// Diagnostic reported where the experimental snapshot members are used.
    /// </summary>
    internal const string DiagnosticId = "FQSI0001";

    /// <summary>
    /// Page that explains the diagnostic.
    /// </summary>
    internal const string DiagnosticUrl = "https://dotnet.stockindicators.dev/guide/styles/stream/persistence";
}

public abstract partial class StreamHub<TIn, TOut> : IChainSnapshotNode, IPersistableChain
{
    /// <summary>
    /// Set when a restore has loaded this hub's record, until its next rebuild notifies observers.
    /// </summary>
    private bool _isRestored;

    /// <summary>
    /// Gets this hub's identity in a snapshot: its kind and every parameter, in the invariant culture,
    /// or <c>null</c> when it has none.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="Name"/>, it never depends on the current culture and leaves no parameter out,
    /// so a snapshot restores on any machine and only into a hub configured the same way. A chain
    /// with a hub that has none cannot be captured.
    /// </remarks>
    private protected virtual string? SnapshotIdentity => null;

    /// <summary>
    /// Gets the shape a snapshot's results must have, from the result type's generated metadata.
    /// </summary>
    private protected virtual string SnapshotResultShape => SnapshotJson<TOut>.Shape;

    /// <summary>
    /// Gets the version of this hub's snapshot record, which leads it.
    /// </summary>
    /// <remarks>
    /// Bump it with any change to what <see cref="WriteBoundaryState"/> or <see cref="WritePrunedResultState"/> writes,
    /// or to the results this hub computes: its record, and those of hubs chained after it, can hold earlier values.
    /// </remarks>
    private protected virtual byte BoundaryStateVersion => 1;

    /// <summary>
    /// Writes the state this hub keeps for its prune boundary beyond the kept items:
    /// the state <see cref="AdvanceBoundary"/> advances, or history kept before the cache head.
    /// The caller holds <see cref="CacheLock"/>.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    private protected virtual void WriteBoundaryState(BinaryWriter writer)
    {
        // no state beyond the kept items by default
    }

    /// <summary>
    /// Reads state written by <see cref="WriteBoundaryState"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <returns>Applies the state, under <see cref="CacheLock"/>.</returns>
    /// <exception cref="InvalidDataException">A value is out of range.</exception>
    private protected virtual Action ReadBoundaryState(BinaryReader reader)
        => static () => { };

    /// <summary>
    /// Writes the members of a kept pruned result that its JSON leaves out, for a hub whose
    /// <see cref="ToIndicator"/> reads them back through <see cref="ResultAt"/>.
    /// The caller holds <see cref="CacheLock"/>.
    /// </summary>
    /// <param name="writer">Record writer.</param>
    /// <param name="result">Kept pruned result.</param>
    private protected virtual void WritePrunedResultState(BinaryWriter writer, TOut result)
    {
        // results carry nothing beyond their JSON by default
    }

    /// <summary>
    /// Reads members written by <see cref="WritePrunedResultState"/>, changing nothing.
    /// </summary>
    /// <param name="reader">Record reader.</param>
    /// <param name="result">Kept pruned result, as its JSON restores it.</param>
    /// <returns>The result with those members.</returns>
    /// <exception cref="InvalidDataException">A value is out of range.</exception>
    private protected virtual TOut ReadPrunedResultState(BinaryReader reader, TOut result) => result;

    /// <summary>
    /// Writes items for a snapshot: as UTF-8 JSON, or in a root hub's binary layout.
    /// </summary>
    /// <param name="results">Copied items.</param>
    /// <returns>The encoded items.</returns>
    private protected virtual byte[] WriteSnapshotResults(TOut[] results)
        => SnapshotJson<TOut>.Write(results);

    /// <summary>
    /// Reads items written by <see cref="WriteSnapshotResults"/>.
    /// </summary>
    /// <param name="items">Encoded items.</param>
    /// <param name="maxCount">Most items the input may hold; more fail before any item is built.</param>
    /// <param name="limit">Names the limit for the error, such as "the cache limit of 150".</param>
    /// <returns>The items.</returns>
    /// <exception cref="InvalidDataException">
    /// The input is not complete items and nothing else, holds more than <paramref name="maxCount"/>,
    /// or holds a value its type cannot hold, such as an undefined enum value.
    /// </exception>
    private protected virtual TOut[] ReadSnapshotResults(ReadOnlySpan<byte> items, int maxCount, string limit)
        => SnapshotJson<TOut>.Read(items, maxCount, limit);

    /// <summary>
    /// Reads items this hub held in its cache. A prune never splits a timestamp and runs before
    /// an item is added, so they pass the cache limit only when one timestamp reaches back that
    /// far, with at most one newer item.
    /// </summary>
    /// <param name="encoded">Encoded items.</param>
    /// <param name="limit">Names the limit for the error.</param>
    /// <returns>The items.</returns>
    /// <exception cref="InvalidDataException">There are more items than a prune would keep, or they cannot be read.</exception>
    private TOut[] ReadCachedItems(ReadOnlySpan<byte> encoded, string limit)
    {
        TOut[] items = ReadSnapshotResults(encoded, SharesTimestamps ? int.MaxValue : MaxCacheSize, limit);
        int excess = items.Length - MaxCacheSize;

        return excess > 0 && items[excess - 1].Timestamp != items[^2].Timestamp
            ? throw new InvalidDataException($"Snapshot holds more items than {limit}.")
            : items;
    }

    /// <inheritdoc/>
    string? ISnapshotLineage.SnapshotLineage => SnapshotLineage;

    /// <inheritdoc/>
    object? ISnapshotLineage.SnapshotRoot => SnapshotRoot;

    /// <inheritdoc/>
    RevisionCounter ISnapshotLineage.Revision => Revision;

    // 1 while a ChainPersistence is open for this root
    private int _activePersistence;

    /// <summary>
    /// Gets the counter of changes to this hub's chain: the root's, shared by every hub chained after it.
    /// </summary>
    private protected RevisionCounter Revision { get; }

    /// <summary>
    /// Gets the chain's revision, which advances whenever anything a snapshot of the chain holds changes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every hub in a chain reads the same revision, its root's. It advances on every change to a hub's
    /// cache in the chain, whether from an added, corrected, inserted, or removed item, a rebuild, a prune,
    /// or a restore, and whenever a hub subscribes to or unsubscribes from a hub in the chain.
    /// Nothing else advances it: reading results, checking <see cref="SupportsSnapshots"/>,
    /// <see cref="CaptureSnapshot"/>, a rejected <see cref="RestoreSnapshot"/>, or adding an item equal
    /// to the one already cached.
    /// </para>
    /// <para>
    /// A process that saves snapshots in the background keeps the revision of its last capture and
    /// captures again only when the revision differs, skipping a chain that has not changed. Read the
    /// revision before capturing: a change between the two then shows up as a new revision on the next
    /// check, rather than being missed. Compare for equality only: the value is 1 on the first read in every process, so it says
    /// nothing about a snapshot from another process.
    /// </para>
    /// <para>
    /// A chain counts changes only once its revision has been read, so a chain nobody saves pays nothing to keep it.
    /// </para>
    /// </remarks>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public long ChainRevision => Revision.Value;

    /// <summary>
    /// Gets the root hub this one is chained after, or <c>null</c> when a provider before it is not a hub.
    /// </summary>
    internal object? SnapshotRoot
        => IsRootHub ? this : (Provider as ISnapshotLineage)?.SnapshotRoot;

    /// <summary>
    /// Gets the identities from the root hub to this one, which a snapshot record is bound to,
    /// or <c>null</c> when this hub or one before it has no snapshot identity.
    /// </summary>
    internal string? SnapshotLineage
    {
        get {
            if (SnapshotIdentity is not string identity)
            {
                return null;
            }

            if (IsRootHub)
            {
                return identity;
            }

            // a provider that is not a hub, such as a custom observable, has no identity either
            return Provider is ISnapshotLineage { SnapshotLineage: string providerLineage }
                ? string.Create(CultureInfo.InvariantCulture, $"{providerLineage}/{identity}")
                : null;
        }
    }

    /// <summary>
    /// Gets a value indicating whether <see cref="CaptureSnapshot"/> and <see cref="RestoreSnapshot"/>
    /// work on this hub.
    /// </summary>
    /// <remarks>
    /// A snapshot holds a whole chain and is taken from its root hub, so this is <c>true</c> only for
    /// a root hub whose every subscribed hub, however deep, supports snapshots, and whose chain feeds
    /// no two-series hub that also reads another chain. Check it before you rely on a chain being
    /// saved: <see cref="CaptureSnapshot"/> refuses, naming each hub that stands in the way, rather
    /// than write a snapshot that could not be restored.
    /// </remarks>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public bool SupportsSnapshots
    {
        get {
            if (!IsRootHub || SnapshotLineage is null)
            {
                return false;
            }

            lock (CacheLock)
            {
                _ = SnapshotDescendants(out List<string> unsupported);
                return unsupported.Count == 0;
            }
        }
    }

    /// <summary>
    /// Captures the chain that starts at this root hub, so a later process can resume streaming
    /// with <see cref="RestoreSnapshot"/> instead of adding the source history again.
    /// </summary>
    /// <remarks>
    /// The snapshot holds the root's cached items and, for every subscribed hub, what it kept
    /// from before its cache. All of it is taken at one point in the root's input. It is bound to
    /// each hub's settings and to the hubs it is chained after. Store the bytes as they are; their
    /// format belongs to the library.
    /// </remarks>
    /// <returns>The snapshot, which does not change as the chain keeps running.</returns>
    /// <exception cref="NotSupportedException">
    /// This hub is not a root hub, a hub in the chain does not support snapshots, or the chain feeds
    /// a two-series hub that also reads another chain; the message names every such hub.
    /// See <see cref="SupportsSnapshots"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The chain holds items from its pruned history out of order, and a restore needs them in time order.
    /// This follows from emptying this hub and adding items from its pruned history, or from restoring an
    /// older snapshot into a used hub that had pruned further. It lasts until newer items replace them.
    /// </exception>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public byte[] CaptureSnapshot()
    {
        string lineage = RequireRootLineage();

        TOut[] items;
        DateTime? prunedThrough;
        List<(string Lineage, Func<byte[]> Encode)> records = [];

        lock (CacheLock)
        {
            List<(IChainSnapshotNode Node, string Lineage)> descendants = RequireSnapshotDescendants();

            if (Cache.Count > 0 && PrunedThrough >= Cache[0].Timestamp)
            {
                throw HistoryOutOfOrder();
            }

            foreach ((IChainSnapshotNode node, string nodeLineage) in descendants)
            {
                records.Add((nodeLineage, node.CopySnapshotRecord()));
            }

            items = Cache.ToArray();
            prunedThrough = PrunedThrough;
        }

        // encoded outside the locks: the copies do not change, and writing them is the slow part
        return new ChainSnapshot(
            ChainSnapshot.CurrentFormatVersion,
            lineage,
            SnapshotResultShape,
            prunedThrough,
            WriteSnapshotResults(items),
            [.. records.Select(static r => new ChainSnapshot.Record(r.Lineage, r.Encode()))]).Write();
    }

    /// <summary>
    /// Replaces this root hub's chain with a snapshot's, then rebuilds every subscribed hub from it.
    /// </summary>
    /// <remarks>
    /// Build the same hubs first, then restore from the root. Each subscribed hub takes the record
    /// with its identity and rebuilds from the restored items and what it kept from before them, so
    /// it holds the results of a chain that never stopped. The chain must match the snapshot hub for
    /// hub: a hub with no record, or a record with no hub, rejects the snapshot, and the message names
    /// each one. To add a hub, restore first and subscribe it afterward; it starts at the restored
    /// cache head, as a hub that subscribes to an already pruned provider does. Restore into new hubs:
    /// a hub keeps the later of its own and the snapshot's pruned boundary, so a used hub that pruned
    /// further refuses items the snapshot's hub accepted. A rejected snapshot leaves every hub's cache,
    /// prune boundary, and fault status as they were.
    /// <para>
    /// A snapshot identifies the chain, not the data that fed it: it cannot tell the instrument,
    /// interval, or source its bars came from. Keep each snapshot with that identity of your own,
    /// and restore it only into the chain for the same stream.
    /// </para>
    /// </remarks>
    /// <param name="snapshot">Bytes from <see cref="CaptureSnapshot"/>.</param>
    /// <exception cref="InvalidDataException">
    /// The bytes are not a snapshot this library version reads; the snapshot is from another kind
    /// of root or with items of another shape; the chain's hubs do not match the snapshot's records;
    /// it holds more items than the cache holds, items out of order, or a pruned boundary that does
    /// not precede them; or a hub's record has a version or length the hub cannot read, keeps other
    /// pruned history than the hub keeps, history that does not precede the restored items, or a
    /// value the hub could never hold, such as a negative counter or an undefined enum value.
    /// </exception>
    /// <exception cref="NotSupportedException">
    /// This hub is not a root hub, a hub in the chain does not support snapshots, or the chain feeds
    /// a two-series hub that also reads another chain; see <see cref="SupportsSnapshots"/>.
    /// </exception>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public void RestoreSnapshot(ReadOnlySpan<byte> snapshot)
        => _ = RestoreChain(snapshot, hubForHub: true);

    /// <summary>
    /// Restores a snapshot into the hubs that match its records.
    /// </summary>
    /// <remarks>
    /// Hubs with one identity compute the same results, so when there are more or fewer of them than records,
    /// each takes the first: a hub that another one creates, such as the Alligator inside Gator, keeps its
    /// record when an equal hub joins the chain. A hub with no record rebuilds from the restored items, as one
    /// that subscribes after the restore does, and a record with no hub is dropped.
    /// </remarks>
    /// <param name="snapshot">Bytes from <see cref="CaptureSnapshot"/>.</param>
    /// <param name="hubForHub">Whether to reject a snapshot unless the chain matches it hub for hub.</param>
    /// <returns>The lineages with no record, and those with no hub.</returns>
    /// <exception cref="InvalidDataException">The snapshot cannot be read, or does not fit the root or a hub it matches.</exception>
    private (IReadOnlyList<string> Added, IReadOnlyList<string> Removed) RestoreChain(ReadOnlySpan<byte> snapshot, bool hubForHub)
    {
        string lineage = RequireRootLineage();

        // items and records stay in the input: nothing is copied before the items are decoded
        ChainSnapshot.View envelope = ChainSnapshot.Open(snapshot);

        if (!string.Equals(envelope.RootLineage, lineage, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Snapshot is for {envelope.RootLineage}, not {lineage}.");
        }

        if (!string.Equals(envelope.ResultShape, SnapshotResultShape, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Snapshot items have the shape {envelope.ResultShape}, not {SnapshotResultShape}.");
        }

        TOut[] items = ReadCachedItems(envelope.Items, $"the cache limit of {MaxCacheSize}");

        ThrowIfNotAscending(items, "items", SharesTimestamps);

        DateTime? head = items.Length > 0 ? items[0].Timestamp : null;

        if (envelope.PrunedThrough >= head)
        {
            throw new InvalidDataException("Snapshot pruned boundary does not precede its items.");
        }

        lock (CacheLock)
        {
            ILookup<string, Range> records = envelope.Records.ToLookup(
                static r => r.Lineage, static r => r.Bytes, StringComparer.Ordinal);
            ILookup<string, IChainSnapshotNode> hubs = RequireSnapshotDescendants().ToLookup(
                static h => h.Lineage, static h => h.Node, StringComparer.Ordinal);

            // pair every hub with its record before anything changes, so a mismatch leaves the chain as it was
            if (hubForHub)
            {
                ThrowIfChainMismatch(
                    [.. hubs.SelectMany(h => Enumerable.Repeat(h.Key, Math.Max(0, h.Count() - records[h.Key].Count())))],
                    [.. records.SelectMany(r => Enumerable.Repeat(r.Key, Math.Max(0, r.Count() - hubs[r.Key].Count())))]);
            }

            List<(IChainSnapshotNode Node, Range Record)> pairs = [];
            foreach (IGrouping<string, IChainSnapshotNode> group in hubs.Where(h => records.Contains(h.Key)))
            {
                IChainSnapshotNode[] nodes = [.. group];
                Range[] saved = [.. records[group.Key]];

                for (int i = 0; i < nodes.Length; i++)
                {
                    pairs.Add((nodes[i], saved[nodes.Length == saved.Length ? i : 0]));
                }
            }

            // decode every record before anything changes, so a rejected snapshot leaves the chain as it was
            Dictionary<object, PreparedSnapshotRecord> prepared = new(pairs.Count, ReferenceEqualityComparer.Instance);
            foreach ((IChainSnapshotNode node, Range record) in pairs)
            {
                prepared[node] = node.PrepareSnapshotRecord(envelope.Body[record]);
            }

            ThrowIfHistoryNotBefore(head, pairs.Select(static p => p.Node), prepared);

            Cache.Clear();

            foreach (TOut item in items)
            {
                Cache.Add(item);
            }

            LastItem = Cache.Count > 0 ? Cache[^1] : default;

            // pruning is irreversible, so a restore can only widen the refused span
            if (envelope.PrunedThrough is DateTime prunedThrough)
            {
                MarkPruned(prunedThrough);
            }

            ResetFault();

            foreach (PreparedSnapshotRecord record in prepared.Values)
            {
                record.Apply();
            }

            // every subscribed hub rebuilds from its boundary over the restored items, as it would for a
            // correction at the cache head; with no items, a rebuild from just past the boundary still
            // loads the state from before it and leaves the results kept from before it in place
            Rebuild(Cache.Count > 0 ? Cache[0].Timestamp : PrunedThrough?.AddTicks(1) ?? DateTime.MinValue);

            return (
                [.. hubs.Select(static h => h.Key).Where(key => !records.Contains(key))],
                [.. records.Select(static r => r.Key).Where(key => !hubs.Contains(key))]);
        }
    }

    /// <summary>
    /// Restores this root hub's chain from a store, then keeps it saved there: in the background
    /// whenever it changed, and a last time when the returned persistence is disposed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Build every hub of the chain, wait for persistence to open, then start adding items: opening
    /// restores the chain, so it refuses a chain that holds items. When the store holds nothing for the
    /// stream, the chain starts empty; add the source's history as usual. When it holds a snapshot,
    /// add the source's items from <see cref="ChainPersistence.ResumeAfter"/> on, or after it when this
    /// hub holds no items.
    /// </para>
    /// <para>
    /// A stream has one record. When the chain's hubs changed since it was saved, the items and every
    /// hub that still matches are restored: <see cref="ChainPersistence.AddedHubs"/> names the hubs with
    /// nothing saved, which are calculated from the restored items, and
    /// <see cref="ChainPersistence.RemovedHubs"/> the saved hubs the chain no longer has.
    /// </para>
    /// <para>
    /// A snapshot <see cref="RestoreSnapshot"/> refuses for any other reason, such as one
    /// this library version cannot read, is refused here too: the chain starts empty,
    /// <see cref="ChainPersistence.RestoreRejection"/> names why, and the next save replaces it.
    /// </para>
    /// <para>
    /// One persistence at a time: dispose the open one before opening the next. An error the store
    /// raises while loading surfaces here, and the chain stays empty.
    /// </para>
    /// </remarks>
    /// <param name="store">Where snapshots are kept.</param>
    /// <param name="stream">Your name for the stream, such as a symbol and interval: the key of its
    /// record. A snapshot cannot tell which source fed it, so give each stream its own name.</param>
    /// <param name="options">Settings, or <c>null</c> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The open persistence, which keeps saving until it is disposed.</returns>
    /// <exception cref="ArgumentException"><paramref name="stream"/> is empty, or an option is out of range.</exception>
    /// <exception cref="InvalidOperationException">
    /// The chain already holds items, one was added while the store loaded, or a persistence for it is still open.
    /// </exception>
    /// <exception cref="NotSupportedException">
    /// This hub is not a root hub, or the chain cannot be captured; see <see cref="SupportsSnapshots"/>.
    /// </exception>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public Task<ChainPersistence> PersistAsync(
        ISnapshotStore store,
        string stream,
        ChainPersistenceOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        _ = RequireRootLineage();

        if (Interlocked.CompareExchange(ref _activePersistence, 1, 0) != 0)
        {
            throw new InvalidOperationException(
                "A persistence for this chain is still open. Dispose it before opening another.");
        }

        return ChainPersistence.OpenAsync(this, store, stream, options, cancellationToken);
    }

    /// <inheritdoc/>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    byte[] IPersistableChain.CaptureSnapshot() => CaptureSnapshot();

    /// <inheritdoc/>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    RestoredChain IPersistableChain.RestoreSnapshot(ReadOnlySpan<byte> snapshot)
    {
        lock (CacheLock)
        {
            ((IPersistableChain)this).ThrowIfHoldsItems();

            (IReadOnlyList<string> added, IReadOnlyList<string> removed) = RestoreChain(snapshot, hubForHub: false);
            DateTime? resumeAfter = Cache.Count > 0 ? Cache[^1].Timestamp : PrunedThrough;

            return resumeAfter is null
                ? new(null, ChainRevision, [], [])
                : new(resumeAfter, ChainRevision, added, removed);
        }
    }

    /// <inheritdoc/>
    void IPersistableChain.ThrowIfHoldsItems()
    {
        lock (CacheLock)
        {
            if (Cache.Count > 0)
            {
                throw new InvalidOperationException(
                    "The chain already holds items. Wait for persistence to open before adding any, so a saved snapshot can restore it.");
            }
        }
    }

    /// <inheritdoc/>
    void IPersistableChain.ThrowIfNotPersistable()
    {
        _ = RequireRootLineage();

        lock (CacheLock)
        {
            _ = RequireSnapshotDescendants();
        }
    }

    /// <inheritdoc/>
    void IPersistableChain.ReleasePersistence() => Volatile.Write(ref _activePersistence, 0);

    /// <inheritdoc/>
    IEnumerable<object> IChainSnapshotNode.SnapshotSubscribers => SnapshotObservers();

    /// <inheritdoc/>
    Func<byte[]> IChainSnapshotNode.CopySnapshotRecord()
    {
        long prunedCount;
        DateTime? prunedThrough;
        TIn[] inputs;
        TOut[] results;
        TOut[] leading;
        byte[] state;

        lock (CacheLock)
        {
            (prunedCount, inputs, results) = CopyPruneBoundary();
            prunedThrough = PrunedThrough;
            leading = CopyLeadingResults();

            if (!IsAscending(inputs, ProviderSharesTimestamps)
                || !IsAscending(results, SharesTimestamps)
                || !IsAscending(leading, SharesTimestamps)
                || OverlapsLeading(results, leading))
            {
                throw HistoryOutOfOrder();
            }

            using MemoryStream stream = new();
            using (BinaryWriter writer = new(stream))
            {
                WriteBoundaryState(writer);

                foreach (TOut result in results)
                {
                    WritePrunedResultState(writer, result);
                }
            }

            state = stream.ToArray();
        }

        return () => SnapshotCodec.Write(BoundaryStateVersion, w => {
            w.Write(prunedCount);
            w.Write(prunedThrough is not null);
            w.Write(prunedThrough is DateTime through ? SnapshotCodec.ToStored(through) : 0L);
            WriteBlock(w, WritePrunedInputs(inputs));
            WriteBlock(w, WritePrunedResults(results));
            WriteBlock(w, WritePrunedResults(leading));
            w.Write(state);
        });
    }

    private static bool OverlapsLeading(TOut[] results, TOut[] leading)
        => results.Length > 0 && leading.Length > 0 && results[^1].Timestamp >= leading[0].Timestamp;

    /// <inheritdoc/>
    object IChainSnapshotNode.SnapshotProvider => Provider;

    /// <inheritdoc/>
    bool IChainSnapshotNode.CanOutgrowProvider => CanOutgrowProvider;

    /// <inheritdoc/>
    PreparedSnapshotRecord IChainSnapshotNode.PrepareSnapshotRecord(ReadOnlySpan<byte> record)
    {
        long prunedCount = 0;
        DateTime? prunedThrough = null;
        TIn[] inputs = [];
        TOut[] results = [];
        byte[] leadingJson = [];
        Action applyState = static () => { };

        SnapshotCodec.Read(record, BoundaryStateVersion, r => {
            prunedCount = r.ReadInt64();
            bool hasPrunedThrough = SnapshotCodec.ReadFlag(r);
            long stored = r.ReadInt64();
            prunedThrough = hasPrunedThrough ? SnapshotCodec.FromStored(stored) : null;
            byte[] inputItems = ReadBlock(r);
            byte[] resultJson = ReadBlock(r);
            leadingJson = ReadBlock(r);
            (inputs, results) = ReadPruneBoundary(prunedCount, inputItems, resultJson);
            applyState = ReadBoundaryState(r);

            for (int i = 0; i < results.Length; i++)
            {
                results[i] = ReadPrunedResultState(r, results[i]);
            }
        });

        TOut[] leading = leadingJson.Length == 0
            ? []
            : ReadCachedItems(leadingJson, $"the cache limit of {MaxCacheSize} of {Name}");

        ThrowIfNotAscending(leading, "leading results", SharesTimestamps);

        if (OverlapsLeading(results, leading))
        {
            throw new InvalidDataException($"{Name} pruned results do not precede its kept results.");
        }

        return new(
            Apply,
            prunedThrough,
            Newest(inputs),
            Newest(results),
            leading.Length > 0 ? leading[0].Timestamp : null,
            Newest(leading));

        static DateTime? Newest<T>(T[] items)
            where T : ISeries
            => items.Length > 0 ? items[^1].Timestamp : null;

        void Apply()
        {
            lock (CacheLock)
            {
                Cache.Clear();

                foreach (TOut result in leading)
                {
                    Cache.Add(result);
                }

                LastItem = Cache.Count > 0 ? Cache[^1] : default;
                LoadPruneBoundary(prunedCount, inputs, results);

                if (prunedThrough is DateTime through)
                {
                    MarkPruned(through);
                }

                ResetFault();
                applyState();
                _isRestored = true;
            }
        }
    }

    /// <summary>
    /// Fails unless each record's kept history is older than the items its hub rebuilds from, which
    /// is before the root's first restored item.
    /// </summary>
    /// <remarks>
    /// A provider that had pruned past that item (Renko with more bricks than its cache holds) moves
    /// the limit to its own boundary, and a hub that can outgrow its provider can prune its results
    /// further still. Leading results end before the provider's first item, which is the root's head or
    /// the provider's own first leading result. When the provider has none, the rebuild recomputes them.
    /// </remarks>
    /// <param name="head">Timestamp of the root's first restored item, if any.</param>
    /// <param name="nodes">The subscribed hubs.</param>
    /// <param name="records">Each hub's decoded record.</param>
    /// <exception cref="InvalidDataException">A kept item is not older than what it precedes.</exception>
    private static void ThrowIfHistoryNotBefore(
        DateTime? head,
        IEnumerable<IChainSnapshotNode> nodes,
        Dictionary<object, PreparedSnapshotRecord> records)
    {
        foreach (IChainSnapshotNode node in nodes)
        {
            PreparedSnapshotRecord record = records[node];
            PreparedSnapshotRecord? provider = records.GetValueOrDefault(node.SnapshotProvider);

            // a comparison with null is false, so a chain restored with no items passes
            bool resultTooNew = node.CanOutgrowProvider
                ? record.NewestResult > record.PrunedThrough
                : IsTooNew(record.NewestResult);

            if (resultTooNew
                || IsTooNew(record.NewestInput)
                || record.NewestLeading >= (provider is null ? head : provider.OldestLeading))
            {
                throw new InvalidDataException($"{node.Name} record holds history that does not precede the restored items.");
            }

            bool IsTooNew(DateTime? newest)
                => newest >= head && !(newest <= provider?.PrunedThrough);
        }
    }

    /// <summary>
    /// Copies the results this hub keeps from before its provider's cache, such as Renko's bricks
    /// from bars its provider pruned. A hub with one result per provider item has none.
    /// The caller holds <see cref="CacheLock"/>.
    /// </summary>
    /// <returns>The leading results, oldest first.</returns>
    private TOut[] CopyLeadingResults()
    {
        if (ProviderCache.Count == 0)
        {
            return [.. Cache];
        }

        DateTime head = ProviderCache[0].Timestamp;
        int count = 0;
        while (count < Cache.Count && Cache[count].Timestamp < head)
        {
            count++;
        }

        TOut[] leading = new TOut[count];
        for (int i = 0; i < count; i++)
        {
            leading[i] = Cache[i];
        }

        return leading;
    }

    /// <summary>
    /// Lists every hub subscribed to this one, however deep, and every hub that keeps the chain from
    /// being captured. Observers that are not hubs hold no chain state and are left out.
    /// The caller holds <see cref="CacheLock"/>.
    /// </summary>
    /// <param name="unsupported">Each hub that keeps the chain from being captured.</param>
    /// <returns>The subscribed hubs, each once, nearest first.</returns>
    private List<IChainSnapshotNode> SnapshotDescendants(out List<string> unsupported)
    {
        List<IChainSnapshotNode> nodes = [];
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance);
        Queue<IChainSnapshotNode> pending = new([this]);
        unsupported = [];

        while (pending.TryDequeue(out IChainSnapshotNode? parent))
        {
            foreach (object subscriber in parent.SnapshotSubscribers)
            {
                if (!seen.Add(subscriber))
                {
                    continue;
                }

                switch (subscriber)
                {
                    case ITwoSeriesLink link when !link.IsWithin(this):
                        AddOnce(unsupported, "a two-series hub that also reads another chain");
                        break;

                    case IChainSnapshotNode node:
                        nodes.Add(node);
                        pending.Enqueue(node);

                        // name only the first hub on a path that has no identity: the hubs after it
                        // have none either, because a lineage includes every hub before it
                        if (node.SnapshotLineage is null && parent.SnapshotLineage is not null)
                        {
                            unsupported.Add($"{node.Name} (no snapshot support yet)");
                        }

                        break;

                    default:
                        // an observer that is not a hub, such as an app's own, holds no chain state
                        break;
                }
            }
        }

        return nodes;

        static void AddOnce(List<string> list, string entry)
        {
            if (!list.Contains(entry))
            {
                list.Add(entry);
            }
        }
    }

    /// <summary>
    /// Lists every hub subscribed to this one, however deep. The caller holds <see cref="CacheLock"/>.
    /// </summary>
    /// <returns>The subscribed hubs, each with its snapshot lineage.</returns>
    /// <exception cref="NotSupportedException">A hub keeps the chain from being captured; the message names each one.</exception>
    private List<(IChainSnapshotNode Node, string Lineage)> RequireSnapshotDescendants()
    {
        List<IChainSnapshotNode> nodes = SnapshotDescendants(out List<string> unsupported);

        return unsupported.Count == 0
            ? [.. nodes.Select(static node => (node, node.SnapshotLineage
                ?? throw new NotSupportedException($"{node.Name} has no snapshot support yet.")))]
            : throw new NotSupportedException(
                $"The chain from {Name} cannot be saved or restored because of {string.Join("; ", unsupported)}, "
                + "and any hubs chained after them.");
    }

    private static void ThrowIfChainMismatch(List<string> missing, List<string> extra)
    {
        if (missing.Count == 0 && extra.Count == 0)
        {
            return;
        }

        List<string> parts = [];
        if (missing.Count > 0)
        {
            parts.Add($"no record for {string.Join(", ", missing)}");
        }

        if (extra.Count > 0)
        {
            parts.Add($"no hub for {string.Join(", ", extra)}");
        }

        throw new InvalidDataException(
            $"Snapshot does not match the chain: {string.Join("; ", parts)}. "
            + "Build the same hubs before restoring, and subscribe new hubs afterward.");
    }

    /// <summary>
    /// Explains a capture of a chain that holds items from its pruned history out of order.
    /// </summary>
    /// <returns>The error to throw.</returns>
    private static InvalidOperationException HistoryOutOfOrder()
        => new("The chain cannot be saved yet: it holds items from its pruned history out of order. "
            + "Its root hub was emptied and then given older items, or an older snapshot was restored into it after it had pruned further. "
            + "Keep streaming until newer items replace them, or add the history to a new chain, "
            + "which a chain with a Renko hub may need, since that hub keeps its bricks.");

    private string RequireRootLineage()
    {
        if (!IsRootHub)
        {
            throw new NotSupportedException(
                $"{Name} is subscribed to a provider; capture and restore the chain from its root hub.");
        }

        return SnapshotLineage ?? throw new NotSupportedException($"{Name} does not support state snapshots.");
    }

    private static void WriteBlock(BinaryWriter writer, byte[] block)
    {
        writer.Write(block.Length);
        writer.Write(block);
    }

    private static byte[] ReadBlock(BinaryReader reader)
    {
        int length = reader.ReadInt32();

        if (length < 0 || length > reader.BaseStream.Length - reader.BaseStream.Position)
        {
            throw new InvalidDataException("Record is shorter than its layout.");
        }

        return reader.ReadBytes(length);
    }
}
