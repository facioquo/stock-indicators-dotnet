using System.Diagnostics.CodeAnalysis;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Identifies a stored chain snapshot: the stream it came from and the chain that captured it.
/// </summary>
/// <remarks>
/// <see cref="Stream"/> is yours, because a snapshot cannot tell which instrument or interval fed
/// it. <see cref="Chain"/> is the library's fingerprint of every hub in the chain and its settings,
/// so a chain built with other settings reads and writes another record.
/// </remarks>
/// <param name="Stream">Your name for the stream, such as a symbol and interval.</param>
/// <param name="Chain">Fingerprint of the chain's hubs: lowercase hexadecimal SHA-256.</param>
[Experimental(SnapshotApi.DiagnosticId, UrlFormat = SnapshotApi.DiagnosticUrl)]
public readonly record struct SnapshotKey(string Stream, string Chain);
