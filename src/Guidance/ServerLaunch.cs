namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>What the server's clients, and released servers that start this one, rely on when they launch it.</summary>
internal static class ServerLaunch
{
    /// <summary>Set to any value, the server downloads no other release's pages. Released servers set it on a server they start.</summary>
    public const string NoHandoffVariable = "STOCK_INDICATORS_GUIDANCE_NO_HANDOFF";

    /// <summary>Passed to the server, it downloads no other release's pages, as when <c>dnx</c> names the version to run.</summary>
    public const string NoHandoffArgument = "--no-handoff";

    /// <summary>
    /// The stderr line the server writes once it reads requests. The 3.1.1 and 3.2.0 servers start the server released
    /// with the workspace's version and relay to it only after this line, so it can't change.
    /// </summary>
    public const string ReadyLine = "stock-indicators-guidance: ready";

    /// <summary>Whether the server may download the package that carries another release's pages.</summary>
    /// <param name="args">The server's command-line arguments.</param>
    /// <param name="noHandoff">The value of <see cref="NoHandoffVariable"/>.</param>
    public static bool AllowsDownloads(IReadOnlyCollection<string> args, string? noHandoff) =>
        string.IsNullOrEmpty(noHandoff) && !args.Contains(NoHandoffArgument, StringComparer.Ordinal);
}
