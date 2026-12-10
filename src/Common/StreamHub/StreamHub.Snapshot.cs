using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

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
    /// <param name="head">Timestamp of the root's first restored bar, if any.</param>
    /// <returns>Applies the record.</returns>
    /// <exception cref="InvalidDataException">The record does not fit this hub.</exception>
    Action PrepareSnapshotRecord(ReadOnlySpan<byte> record, DateTime? head);
}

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
    /// Bump it with any change to what <see cref="WriteBoundaryState"/> or <see cref="WritePrunedResultState"/> writes.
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
    /// Writes items for a snapshot.
    /// </summary>
    /// <param name="results">Copied items.</param>
    /// <returns>UTF-8 JSON.</returns>
    private protected virtual byte[] WriteSnapshotResults(TOut[] results)
        => SnapshotJson<TOut>.Write(results);

    /// <summary>
    /// Reads items written by <see cref="WriteSnapshotResults"/>.
    /// </summary>
    /// <param name="json">UTF-8 JSON.</param>
    /// <param name="maxCount">Most items the JSON may hold; more fail before any item is built.</param>
    /// <param name="limit">Names the limit for the error, such as "the cache limit of 150".</param>
    /// <returns>The items.</returns>
    /// <exception cref="InvalidDataException">
    /// The JSON is not complete items with no other members, holds more than <paramref name="maxCount"/>,
    /// or holds an enum value its type does not define.
    /// </exception>
    private protected virtual TOut[] ReadSnapshotResults(ReadOnlySpan<byte> json, int maxCount, string limit)
        => SnapshotJson<TOut>.Read(json, maxCount, limit);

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
    /// check, rather than being missed. Compare for equality only: the value starts at zero in every process, so it says nothing
    /// about a snapshot from another process.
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
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public byte[] CaptureSnapshot() => CaptureChain(out _);

    /// <inheritdoc cref="CaptureSnapshot()"/>
    /// <param name="fingerprint">Fingerprint of the hubs the snapshot holds, taken with it.</param>
    internal byte[] CaptureChain(out string fingerprint)
    {
        string lineage = RequireRootLineage();

        TOut[] items;
        DateTime? prunedThrough;
        List<(string Lineage, Func<byte[]> Encode)> records = [];

        lock (CacheLock)
        {
            foreach (IChainSnapshotNode node in RequireSnapshotDescendants())
            {
                records.Add((node.SnapshotLineage!, node.CopySnapshotRecord()));
            }

            items = Cache.ToArray();
            prunedThrough = PrunedThrough;
        }

        fingerprint = ChainFingerprint(lineage, records.Select(static r => r.Lineage));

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
    {
        string lineage = RequireRootLineage();

        ChainSnapshot envelope = ChainSnapshot.Read(snapshot);

        if (!string.Equals(envelope.RootLineage, lineage, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Snapshot is for {envelope.RootLineage}, not {lineage}.");
        }

        if (!string.Equals(envelope.ResultShape, SnapshotResultShape, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Snapshot items have the shape {envelope.ResultShape}, not {SnapshotResultShape}.");
        }

        TOut[] items = ReadSnapshotResults(envelope.Items, MaxCacheSize, $"the cache limit of {MaxCacheSize}");

        ThrowIfNotAscending(items, "items");

        DateTime? head = items.Length > 0 ? items[0].Timestamp : null;

        if (envelope.PrunedThrough >= head)
        {
            throw new InvalidDataException("Snapshot pruned boundary does not precede its items.");
        }

        lock (CacheLock)
        {
            Dictionary<string, Queue<ChainSnapshot.Record>> records = new(StringComparer.Ordinal);
            foreach (ChainSnapshot.Record record in envelope.Records)
            {
                if (!records.TryGetValue(record.Lineage, out Queue<ChainSnapshot.Record>? queue))
                {
                    records[record.Lineage] = queue = new();
                }

                queue.Enqueue(record);
            }

            // pair every hub with its record before anything changes, so a mismatch leaves the chain as it was
            List<(IChainSnapshotNode Node, ChainSnapshot.Record Record)> pairs = [];
            List<string> missing = [];
            foreach (IChainSnapshotNode node in RequireSnapshotDescendants())
            {
                if (records.TryGetValue(node.SnapshotLineage!, out Queue<ChainSnapshot.Record>? queue)
                    && queue.TryDequeue(out ChainSnapshot.Record? record))
                {
                    pairs.Add((node, record));
                }
                else
                {
                    missing.Add(node.SnapshotLineage!);
                }
            }

            ThrowIfChainMismatch(missing, [.. records.Values.SelectMany(static q => q).Select(static r => r.Lineage)]);

            // decode every record before anything changes, so a rejected snapshot leaves the chain as it was
            List<Action> apply = [.. pairs.Select(p => p.Node.PrepareSnapshotRecord(p.Record.Bytes, head))];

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

            foreach (Action applyRecord in apply)
            {
                applyRecord();
            }

            // every subscribed hub rebuilds from its boundary over the restored items,
            // as it would for a correction at the cache head
            if (Cache.Count > 0)
            {
                Rebuild(Cache[0].Timestamp);
            }
        }
    }

    /// <summary>
    /// Restores this root hub's chain from a store, then keeps it saved there: in the background
    /// whenever it changed, and a last time when the returned persistence is disposed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Build every hub of the chain first, then open persistence, then start adding items: a restore
    /// replaces the chain's state, as <see cref="RestoreSnapshot"/> does. When the store holds no
    /// snapshot for this stream and chain, the chain starts as built; add the source's history as
    /// usual. When it holds one, add the source's items from <see cref="ChainPersistence.ResumeAfter"/> on.
    /// </para>
    /// <para>
    /// Records are keyed by <paramref name="stream"/> and a fingerprint of the chain's hubs and their
    /// settings, so a chain built with other settings starts cold rather than restoring another
    /// chain's state. A saved snapshot this library version cannot read, or one that does not fit the
    /// chain, is refused: the chain starts as built, <see cref="ChainPersistence.RestoreRejection"/>
    /// says why, and the next save replaces it.
    /// </para>
    /// <para>
    /// One persistence at a time: dispose the open one before opening the next. An error the store
    /// raises while loading surfaces here, and the chain stays as built.
    /// </para>
    /// </remarks>
    /// <param name="store">Where snapshots are kept.</param>
    /// <param name="stream">Your name for the stream, such as a symbol and interval. A snapshot cannot
    /// tell which source fed it, so give each stream its own name.</param>
    /// <param name="options">Settings, or <c>null</c> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The open persistence, which keeps saving until it is disposed.</returns>
    /// <exception cref="ArgumentException"><paramref name="stream"/> is empty, or an option is out of range.</exception>
    /// <exception cref="InvalidOperationException">A persistence for this chain is still open.</exception>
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

    /// <summary>
    /// Fingerprints the chain as it is built now. See <see cref="SnapshotKey.Chain"/>.
    /// </summary>
    /// <returns>Lowercase hexadecimal SHA-256 of the root's identity and every subscribed hub's lineage.</returns>
    /// <exception cref="NotSupportedException">The chain cannot be captured.</exception>
    internal string SnapshotFingerprint()
    {
        string lineage = RequireRootLineage();

        lock (CacheLock)
        {
            return ChainFingerprint(lineage, RequireSnapshotDescendants().Select(static n => n.SnapshotLineage!));
        }
    }

    /// <inheritdoc/>
    string IPersistableChain.SnapshotFingerprint() => SnapshotFingerprint();

    /// <inheritdoc/>
    byte[] IPersistableChain.CaptureChain(out string fingerprint) => CaptureChain(out fingerprint);

    /// <inheritdoc/>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    void IPersistableChain.RestoreSnapshot(ReadOnlySpan<byte> snapshot) => RestoreSnapshot(snapshot);

    /// <inheritdoc/>
    DateTime? IPersistableChain.NewestTimestamp
    {
        get {
            lock (CacheLock)
            {
                return Cache.Count > 0 ? Cache[^1].Timestamp : null;
            }
        }
    }

    /// <inheritdoc/>
    void IPersistableChain.ReleasePersistence() => Volatile.Write(ref _activePersistence, 0);

    /// <summary>
    /// Hashes the root's identity and the subscribed hubs' lineages, in ordinal order so the order
    /// hubs subscribed in does not matter. Each part is written after its length, so no two chains
    /// share an input.
    /// </summary>
    /// <param name="rootLineage">The root hub's identity.</param>
    /// <param name="lineages">Every subscribed hub's lineage.</param>
    /// <returns>Lowercase hexadecimal SHA-256.</returns>
    private static string ChainFingerprint(string rootLineage, IEnumerable<string> lineages)
    {
        StringBuilder text = new();
        foreach (string part in lineages.Order(StringComparer.Ordinal).Prepend(rootLineage))
        {
            text.Append(part.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(part);
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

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

    /// <inheritdoc/>
    Action IChainSnapshotNode.PrepareSnapshotRecord(ReadOnlySpan<byte> record, DateTime? head)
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
            byte[] inputJson = ReadBlock(r);
            byte[] resultJson = ReadBlock(r);
            leadingJson = ReadBlock(r);
            (inputs, results) = ReadPruneBoundary(prunedCount, inputJson, resultJson);
            applyState = ReadBoundaryState(r);

            for (int i = 0; i < results.Length; i++)
            {
                results[i] = ReadPrunedResultState(r, results[i]);
            }
        });

        TOut[] leading = leadingJson.Length == 0
            ? []
            : ReadSnapshotResults(leadingJson, MaxCacheSize, $"the cache limit of {MaxCacheSize} of {Name}");

        ThrowIfNotAscending(leading, "leading results");
        ThrowIfBoundaryNotBefore(inputs, results, leading, head);

        return () => {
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
            }
        };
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
    /// <returns>The subscribed hubs, each with a snapshot lineage.</returns>
    /// <exception cref="NotSupportedException">A hub keeps the chain from being captured; the message names each one.</exception>
    private List<IChainSnapshotNode> RequireSnapshotDescendants()
    {
        List<IChainSnapshotNode> nodes = SnapshotDescendants(out List<string> unsupported);

        return unsupported.Count == 0
            ? nodes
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
