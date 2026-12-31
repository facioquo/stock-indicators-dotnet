using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Keeps a chain saved in an <see cref="ISnapshotStore"/>: it restores the chain when it opens,
/// saves it in the background whenever it changed, and saves it a last time when disposed.
/// </summary>
/// <remarks>
/// <para>
/// Open one with <see cref="StreamHub{TIn, TOut}.PersistAsync"/> on the chain's root hub. Adding to
/// the chain costs nothing extra: the saver wakes every <see cref="ChainPersistenceOptions.Interval"/>,
/// compares <see cref="StreamHub{TIn, TOut}.ChainRevision"/> with the revision it last saved, and
/// captures only when they differ. A capture copies the chain under its locks and encodes the copy
/// outside them, so adding waits for a copy of the cache, never for encoding or storage.
/// </para>
/// <para>
/// A background save that fails is reported to <see cref="ChainPersistenceOptions.SaveFailed"/>,
/// kept in <see cref="LastSaveError"/>, and retried on the next interval. It never faults the chain.
/// An unplanned stop loses what changed since the last successful save; after a restore, add the
/// source's items from <see cref="ResumeAfter"/> on, or after it when the root holds no items.
/// </para>
/// <para>
/// With a <see cref="StreamFeed{TIn}"/>, dispose the feed first, so its queued items reach the chain
/// before the last save.
/// </para>
/// </remarks>
[Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
public sealed class ChainPersistence : IAsyncDisposable
{
    /// <summary>
    /// A revision no chain reports: they start at 1.
    /// </summary>
    private const long NeverSaved = -1;

    private readonly IPersistableChain _chain;
    private readonly ISnapshotStore _store;
    private readonly ChainPersistenceOptions _options;

    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "DisposeCore disposes it, once.")]
    private readonly CancellationTokenSource _stop = new();

    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "DisposeCore disposes it, once.")]
    private readonly SemaphoreSlim _saving = new(1, 1);

    private readonly Lazy<Task> _disposal;
    private Task _saver = Task.CompletedTask;
    private long _savedRevision;
    private volatile Exception? _lastSaveError;

    private ChainPersistence(
        IPersistableChain chain,
        ISnapshotStore store,
        string stream,
        ChainPersistenceOptions options,
        long savedRevision,
        RestoredChain? restored,
        InvalidDataException? restoreRejection)
    {
        _chain = chain;
        _store = store;
        _options = options;
        _savedRevision = savedRevision;
        _disposal = new Lazy<Task>(DisposeCore);
        Stream = stream;
        ResumeAfter = restored?.ResumeAfter;
        AddedHubs = restored?.AddedHubs ?? [];
        RemovedHubs = restored?.RemovedHubs ?? [];
        RestoreRejection = restoreRejection;
    }

    /// <summary>
    /// Gets your name for the stream: the key of its record in the store.
    /// </summary>
    public string Stream { get; }

    /// <summary>
    /// Gets a value indicating whether the chain was restored from a saved snapshot when this opened.
    /// </summary>
    public bool Restored => ResumeAfter is not null;

    /// <summary>
    /// Gets the timestamp of the newest item the restore brought back, or <c>null</c> when nothing
    /// was restored. Add the source's items from this timestamp on: an item equal to one already
    /// cached changes nothing, and a corrected one replaces it. When the restored root holds no items,
    /// because they were all removed before the save, this is the newest item it pruned: add only the
    /// items after it, since the chain already counts that one.
    /// </summary>
    public DateTime? ResumeAfter { get; }

    /// <summary>
    /// Gets the hubs with nothing saved when the chain was restored, such as <c>BARS/EMA(20)</c>, with
    /// any that an indicator builds on, such as the Alligator inside Gator. Each was
    /// calculated from the restored items, so one whose value builds on its whole history, such as OBV, starts
    /// at the oldest restored item. Empty when every hub matched or nothing was restored.
    /// </summary>
    public IReadOnlyList<string> AddedHubs { get; }

    /// <summary>
    /// Gets the saved hubs that the restored chain no longer has. The next save drops what was kept for
    /// them. Empty when every hub matched or nothing was restored.
    /// </summary>
    public IReadOnlyList<string> RemovedHubs { get; }

    /// <summary>
    /// Gets why the saved snapshot was refused, or <c>null</c>, such as a format that could not be read or a
    /// checksum that did not match. A refused snapshot leaves the chain empty, and the next save replaces it.
    /// </summary>
    public InvalidDataException? RestoreRejection { get; }

    /// <summary>
    /// Gets the error of the last background save, or <c>null</c> when it succeeded or none failed yet.
    /// </summary>
    public Exception? LastSaveError => _lastSaveError;

    /// <summary>
    /// Opens persistence for a chain: loads and restores its snapshot, then starts the saver.
    /// </summary>
    /// <param name="chain">The chain's root.</param>
    /// <param name="store">Where snapshots are kept.</param>
    /// <param name="stream">Your name for the stream.</param>
    /// <param name="options">Settings, or <c>null</c> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The open persistence.</returns>
    internal static async Task<ChainPersistence> OpenAsync(
        IPersistableChain chain,
        ISnapshotStore store,
        string stream,
        ChainPersistenceOptions? options,
        CancellationToken cancellationToken)
    {
        try
        {
            options ??= new();
            ArgumentNullException.ThrowIfNull(store);
            ArgumentException.ThrowIfNullOrWhiteSpace(stream);
            ArgumentNullException.ThrowIfNull(options.TimeProvider, nameof(options));
            ArgumentOutOfRangeException.ThrowIfLessThan(options.Interval, ChainPersistenceOptions.MinInterval, nameof(options));

            chain.ThrowIfNotPersistable();

            // read before the check: an item added at any later point counts as a change to save
            long savedRevision = chain.ChainRevision;
            chain.ThrowIfHoldsItems();

            byte[]? saved = await store.LoadAsync(stream, cancellationToken).ConfigureAwait(false);

            RestoredChain? restored = null;
            InvalidDataException? rejection = null;

            if (saved is null)
            {
                // refused as with a snapshot, so the mistake shows on the first run
                chain.ThrowIfHoldsItems();
            }
            else
            {
                try
                {
                    restored = chain.RestoreSnapshot(saved);

                    // a record of other hubs is out of date, so the next save replaces it even when no item arrives
                    bool matched = restored.AddedHubs.Count == 0 && restored.RemovedHubs.Count == 0;
                    savedRevision = matched ? restored.Revision : NeverSaved;
                }
                catch (InvalidDataException ex)
                {
                    rejection = ex;
                }
            }

            ChainPersistence persistence = new(
                chain, store, stream, options, savedRevision, restored, rejection);

            persistence._saver = persistence.RunSaver(persistence._stop.Token);
            return persistence;
        }
        catch
        {
            chain.ReleasePersistence();
            throw;
        }
    }

    /// <summary>
    /// Saves the chain now when it changed since the last save.
    /// </summary>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes when the chain is saved.</returns>
    /// <exception cref="ObjectDisposedException">This persistence is disposed.</exception>
    /// <exception cref="NotSupportedException">A hub in the chain does not support snapshots.</exception>
    /// <exception cref="InvalidOperationException">The chain was emptied and then given items from its pruned history.</exception>
    /// <remarks>Any error from the store surfaces here, unlike a background save's.</remarks>
    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposal.IsValueCreated, this);
        return SaveIfChanged(cancellationToken);
    }

    /// <summary>
    /// Stops background saves, waits for one under way, then saves the chain a last time when it changed.
    /// </summary>
    /// <returns>A task that completes when the chain is saved.</returns>
    /// <remarks>
    /// A failed last save throws here. Every call returns the same disposal. The chain stays usable,
    /// and another persistence can open for it afterward.
    /// </remarks>
    public ValueTask DisposeAsync() => new(_disposal.Value);

    private async Task DisposeCore()
    {
        try
        {
            await _stop.CancelAsync().ConfigureAwait(false);
            await _saver.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await SaveIfChanged(CancellationToken.None).ConfigureAwait(false);

            // a SaveFailed callback that threw stopped the saver
            if (_saver.Exception?.InnerException is Exception callbackFault)
            {
                ExceptionDispatchInfo.Throw(callbackFault);
            }
        }
        finally
        {
            _stop.Dispose();
            _saving.Dispose();
            _chain.ReleasePersistence();
        }
    }

    private async Task RunSaver(CancellationToken stop)
    {
        TimeProvider time = _options.TimeProvider;
        TimeSpan interval = _options.Interval;

        try
        {
            // chains opened together start apart, so their saves do not all land at once;
            // string hashes vary by process, so this spreads streams without a random source
            double offset = unchecked((uint)Stream.GetHashCode(StringComparison.Ordinal)) / (double)uint.MaxValue;
            await Task.Delay(interval * offset, time, stop).ConfigureAwait(false);

            using PeriodicTimer timer = new(interval, time);

            do
            {
                await SaveInBackground(stop).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stop).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // disposal stops the saver; the last save follows it
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The store is caller code: a background save reports any failure and retries, and never faults the chain.")]
    private async Task SaveInBackground(CancellationToken stop)
    {
        try
        {
            await SaveIfChanged(stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _lastSaveError = ex;
            _options.SaveFailed?.Invoke(ex);
        }
    }

    private async Task SaveIfChanged(CancellationToken cancellationToken)
    {
        await _saving.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            // read before the capture: a change during it shows as a new revision next time
            long revision = _chain.ChainRevision;

            if (revision == _savedRevision)
            {
                return;
            }

            byte[] snapshot = _chain.CaptureSnapshot();

            await _store.SaveAsync(Stream, snapshot, cancellationToken).ConfigureAwait(false);

            _savedRevision = revision;
            _lastSaveError = null;
        }
        finally
        {
            _saving.Release();
        }
    }
}
