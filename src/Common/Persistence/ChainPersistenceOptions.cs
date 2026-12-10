using System.Diagnostics.CodeAnalysis;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Settings for a <see cref="ChainPersistence"/>.
/// </summary>
[Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
public sealed record ChainPersistenceOptions
{
    /// <summary>
    /// The shortest <see cref="Interval"/> allowed.
    /// </summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets how often the chain is checked and, when it changed, saved. Defaults to 30 seconds;
    /// at least <see cref="MinInterval"/>.
    /// </summary>
    /// <remarks>
    /// An unplanned stop loses what changed since the last save: about one interval.
    /// </remarks>
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets a callback for each background save that fails, or <c>null</c>. The save is retried on
    /// the next interval. It runs on the saver's thread and must not throw: an exception it throws
    /// stops background saves and surfaces from <see cref="ChainPersistence.DisposeAsync"/>.
    /// </summary>
    public Action<Exception>? SaveFailed { get; init; }

    /// <summary>
    /// Gets the clock the saver waits on. Defaults to <see cref="TimeProvider.System"/>.
    /// </summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
