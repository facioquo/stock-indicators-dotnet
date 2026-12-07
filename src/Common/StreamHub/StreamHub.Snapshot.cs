using System.Diagnostics.CodeAnalysis;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// How a hub's internal state is carried in a snapshot.
/// </summary>
internal enum SnapshotStateKind
{
    /// <summary>
    /// The hub cannot be captured or restored.
    /// </summary>
    Unsupported = 0,

    /// <summary>
    /// The state is rebuilt from the restored caches, as a correction rebuilds it.
    /// </summary>
    Derived = 1,

    /// <summary>
    /// The hub writes its state in its own versioned encoding.
    /// </summary>
    Encoded = 2
}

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

public abstract partial class StreamHub<TIn, TOut> : ISnapshotLineage
{
    /// <summary>
    /// Gets how this hub's internal state is carried in a snapshot.
    /// </summary>
    /// <remarks>
    /// <see cref="SnapshotStateKind.Derived"/> is the one-line opt-in for a hub whose
    /// <see cref="RollbackState"/> rebuilds every state field from the caches: after a restore
    /// the base calls it for the newest item, as a correction would.
    /// <see cref="SnapshotStateKind.Encoded"/> is for a hub that cannot rebuild its state that way,
    /// such as one with a rollback ring; it overrides <see cref="CaptureSnapshotState"/> and
    /// <see cref="RestoreSnapshotState"/>. Either way the hub also overrides <see cref="SnapshotIdentity"/>.
    /// </remarks>
    private protected virtual SnapshotStateKind SnapshotState => SnapshotStateKind.Unsupported;

    /// <summary>
    /// Gets this hub's identity in a snapshot: its kind and every parameter, in the invariant culture,
    /// or <c>null</c> when it has none.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="Name"/>, it never depends on the current culture and leaves no parameter out,
    /// so a snapshot restores on any machine and only into a hub configured the same way. A hub without
    /// one cannot be captured, and neither can any hub chained after it: a display name would bind the
    /// snapshot to a culture, or to two hubs whose names hide a parameter.
    /// </remarks>
    private protected virtual string? SnapshotIdentity => null;

    /// <summary>
    /// Gets the shape a snapshot's results must have, from the result type's generated metadata.
    /// </summary>
    private protected virtual string SnapshotResultShape => SnapshotJson<TOut>.Shape;

    /// <inheritdoc/>
    string? ISnapshotLineage.SnapshotLineage => SnapshotLineage;

    /// <summary>
    /// Gets the identities from the root hub to this one, which a snapshot is bound to,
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
    /// Encodes the hub's internal indicator state as of its newest cached item.
    /// </summary>
    /// <returns>The encoded state.</returns>
    /// <exception cref="NotSupportedException">The hub does not encode its state.</exception>
    private protected virtual byte[] CaptureSnapshotState()
        => throw new NotSupportedException($"{Name} does not encode its state.");

    /// <summary>
    /// Restores internal indicator state written by <see cref="CaptureSnapshotState"/>,
    /// decoding all of it before changing anything.
    /// </summary>
    /// <param name="state">Encoded state.</param>
    /// <exception cref="InvalidDataException">The state has a version or length the hub cannot read.</exception>
    /// <exception cref="NotSupportedException">The hub does not encode its state.</exception>
    private protected virtual void RestoreSnapshotState(ReadOnlySpan<byte> state)
        => throw new NotSupportedException($"{Name} does not encode its state.");

    /// <summary>
    /// Writes results for a snapshot.
    /// </summary>
    /// <param name="results">Copy of the result cache.</param>
    /// <returns>UTF-8 JSON.</returns>
    private protected virtual byte[] WriteSnapshotResults(TOut[] results)
        => SnapshotJson<TOut>.Write(results);

    /// <summary>
    /// Reads results written by <see cref="WriteSnapshotResults"/>.
    /// </summary>
    /// <param name="json">UTF-8 JSON.</param>
    /// <returns>The results.</returns>
    /// <exception cref="InvalidDataException">The JSON is not complete results with no other members.</exception>
    private protected virtual TOut[] ReadSnapshotResults(ReadOnlySpan<byte> json)
        => SnapshotJson<TOut>.Read(json);

    /// <summary>
    /// Gets a value indicating whether <see cref="CaptureSnapshot"/> and <see cref="RestoreSnapshot"/>
    /// work on this hub.
    /// </summary>
    /// <remarks>
    /// It is <c>false</c> for a hub that does not support snapshots, and for a hub chained after one,
    /// since a snapshot is bound to every hub before it.
    /// </remarks>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public bool SupportsSnapshots => SnapshotState != SnapshotStateKind.Unsupported && SnapshotLineage is not null;

    /// <summary>
    /// Captures the result cache and internal state, so a later process can resume
    /// streaming with <see cref="RestoreSnapshot"/> instead of replaying the source history.
    /// </summary>
    /// <remarks>
    /// The snapshot is bound to this hub's settings, to the hubs it is chained after, and to the
    /// shape of its results. Store the bytes as they are; their format belongs to the library.
    /// </remarks>
    /// <returns>The snapshot, which does not change as the hub keeps running.</returns>
    /// <exception cref="NotSupportedException">
    /// The hub, or a hub it is chained after, does not support snapshots; see <see cref="SupportsSnapshots"/>.
    /// </exception>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public byte[] CaptureSnapshot()
    {
        SnapshotStateKind kind = SnapshotState;
        string lineage = RequireLineage(kind);

        TOut[] results;
        byte[] state;
        DateTime? prunedThrough;
        (long PrunedCount, TIn[] Inputs, TOut[] Results) boundary;

        lock (CacheLock)
        {
            state = kind == SnapshotStateKind.Derived
                ? SnapshotCodec.Write(SnapshotCodec.DerivedStateVersion, static _ => { })
                : CaptureSnapshotState();
            results = Cache.ToArray();
            prunedThrough = PrunedThrough;
            boundary = CopyPruneBoundary();
        }

        // encoded outside the lock: the copied results do not change, and writing them is the slow part
        return new HubSnapshot(
            HubSnapshot.CurrentFormatVersion,
            lineage,
            SnapshotResultShape,
            prunedThrough,
            WriteSnapshotResults(results),
            state,
            boundary.PrunedCount,
            WritePrunedInputs(boundary.Inputs),
            WritePrunedResults(boundary.Results)).Write();
    }

    /// <summary>
    /// Replaces the result cache and internal state with a snapshot's, without notifying observers.
    /// </summary>
    /// <remarks>
    /// Restore from the root hub outward: a chained hub's provider must already hold the
    /// inputs its restored results were computed from. Subscribers are not told, so
    /// restore each of them the same way; one that does not support snapshots keeps its
    /// old cache, and needs <c>Rebuild()</c> after its provider is restored.
    /// A hub keeps the later of its own and the snapshot's pruned boundary, so restore into
    /// a fresh hub: a used hub that pruned further refuses bars the snapshot's hub accepted.
    /// The snapshot also carries the history the hub kept from before its cache, so a
    /// correction at the head of a pruned cache rebuilds as it would have without a restart.
    /// A rejected snapshot leaves the hub as it was.
    /// </remarks>
    /// <param name="snapshot">Bytes from <see cref="CaptureSnapshot"/>.</param>
    /// <exception cref="InvalidDataException">
    /// The bytes are not a snapshot this library version reads; the snapshot is from a hub with
    /// other settings, chained after other hubs, or with results of another shape; it holds more
    /// results than the cache holds, or results out of order or not lined up with the provider's
    /// inputs; it keeps more pruned history than the hub keeps, or history that does not precede
    /// the caches; or its state has a version or length the hub cannot read.
    /// </exception>
    /// <exception cref="NotSupportedException">
    /// The hub, or a hub it is chained after, does not support snapshots; see <see cref="SupportsSnapshots"/>.
    /// </exception>
    [Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
    public void RestoreSnapshot(ReadOnlySpan<byte> snapshot)
    {
        SnapshotStateKind kind = SnapshotState;
        string lineage = RequireLineage(kind);

        HubSnapshot envelope = HubSnapshot.Read(snapshot);

        if (!string.Equals(envelope.Lineage, lineage, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Snapshot is for {envelope.Lineage}, not {lineage}.");
        }

        if (!string.Equals(envelope.ResultShape, SnapshotResultShape, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Snapshot results have the shape {envelope.ResultShape}, not {SnapshotResultShape}.");
        }

        TOut[] results = ReadSnapshotResults(envelope.Results);
        (long prunedCount, TIn[] prunedInputs, TOut[] prunedResults) = ReadPruneBoundary(envelope);

        if (results.Length > MaxCacheSize)
        {
            throw new InvalidDataException(
                $"Snapshot holds {results.Length} results, more than the cache limit of {MaxCacheSize}.");
        }

        if (kind == SnapshotStateKind.Derived)
        {
            SnapshotCodec.Read(envelope.State, SnapshotCodec.DerivedStateVersion, static _ => { });
        }

        lock (CacheLock)
        {
            if (IsRootHub)
            {
                ThrowIfNotAscending(results, "results");
            }
            else
            {
                ThrowIfNotAlignedWithProvider(results);
            }

            ThrowIfBoundaryNotBefore(prunedInputs, prunedResults, results);

            if (kind == SnapshotStateKind.Encoded)
            {
                RestoreSnapshotState(envelope.State);
            }

            Cache.Clear();

            foreach (TOut result in results)
            {
                Cache.Add(result);
            }

            LastItem = Cache.Count > 0 ? Cache[^1] : default;
            LoadPruneBoundary(prunedCount, prunedInputs, prunedResults);

            // pruning is irreversible, so a restore can only widen the refused span
            if (envelope.PrunedThrough is DateTime prunedThrough)
            {
                MarkPruned(prunedThrough);
            }

            ResetFault();

            // rebuild the state for the newest item, as a correction after it would;
            // a root hub's cache is its whole state
            if (kind == SnapshotStateKind.Derived && !IsRootHub)
            {
                RollbackState(Cache.Count - 1);
            }
        }
    }

    private string RequireLineage(SnapshotStateKind kind)
    {
        if (kind == SnapshotStateKind.Unsupported)
        {
            throw new NotSupportedException($"{Name} does not support state snapshots.");
        }

        return SnapshotLineage ?? throw new NotSupportedException(
            $"{Name} is chained after a hub that does not support state snapshots.");
    }

    /// <summary>
    /// Fails unless a chained hub's restored results line up with its provider's cache.
    /// </summary>
    /// <remarks>
    /// The default expects one result per provider item, at the same timestamp, which the derived
    /// rebuild after a restore relies on too. A hub with another timeline, such as one that
    /// aggregates or skips provider items, overrides it with its own rule.
    /// </remarks>
    /// <param name="results">Results read from the snapshot.</param>
    /// <exception cref="InvalidDataException">The results do not line up with the provider.</exception>
    private protected virtual void ThrowIfNotAlignedWithProvider(TOut[] results)
    {
        bool aligned = results.Length == ProviderCache.Count;

        for (int i = 0; aligned && i < results.Length; i++)
        {
            aligned = results[i].Timestamp == ProviderCache[i].Timestamp;
        }

        if (!aligned)
        {
            throw new InvalidDataException(
                $"{Name} results do not line up with its provider; restore the provider first.");
        }
    }
}
