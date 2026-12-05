using System.Diagnostics;
using System.Text.RegularExpressions;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>
/// Hands the session to the server released with the library version the workspace resolves, so its pages
/// match that version. The released servers share one package id and ship one per library version.
/// </summary>
internal static partial class VersionHandoff
{
    /// <summary>The server's NuGet tool package id.</summary>
    public const string ToolPackageId = "FacioQuo.Stock.Indicators.Guidance";

    /// <summary>Set to any value, the server answers itself rather than handing off; set on every server it starts.</summary>
    public const string NoHandoffVariable = "STOCK_INDICATORS_GUIDANCE_NO_HANDOFF";

    /// <summary>Passed to the server, it answers itself, as when <c>dnx</c> names the version to run.</summary>
    public const string NoHandoffArgument = "--no-handoff";

    /// <summary>The stderr line a server writes once it reads requests, which tells the server that started it to relay.</summary>
    public const string ReadyLine = "stock-indicators-guidance: ready";

    /// <summary>The library version to hand off to, or <see langword="null"/> to answer here.</summary>
    /// <param name="workspace">The folder whose projects name the version.</param>
    /// <param name="ownVersion">This server's version, which is the library version it was released with.</param>
    /// <param name="released">
    /// Whether this server is a released one, with pages packed beside it; one built from source never hands off.
    /// </param>
    /// <param name="args">The server's command-line arguments.</param>
    /// <param name="noHandoff">The value of <see cref="NoHandoffVariable"/>.</param>
    public static string? Target(string workspace, string ownVersion, bool released, IReadOnlyCollection<string> args, string? noHandoff)
    {
        if (!released || !string.IsNullOrEmpty(noHandoff) || args.Contains(NoHandoffArgument, StringComparer.Ordinal))
        {
            return null;
        }

        LibraryVersionReport report;

        try
        {
            report = ResolvedVersionFinder.Find(workspace, workspace);
        }
        // A workspace the finder can't read is the tools' question to answer, not the start's.
        catch (Exception ex) when (ex is FileNotFoundException or ArgumentException or System.Xml.XmlException or IOException or UnauthorizedAccessException)
        {
            return null;
        }

        // Projects on several versions have no one server to hand to, and each tool call names its project.
        return report.Version is { } version
            && !version.Equals(ownVersion, StringComparison.OrdinalIgnoreCase)
            && PackageVersion().IsMatch(version)
            ? version
            : null;
    }

    /// <summary>
    /// Starts the server released with <paramref name="version"/> through <c>dotnet dnx</c> and relays
    /// <paramref name="input"/> and <paramref name="output"/> to it once it is ready.
    /// </summary>
    /// <param name="version">The library version whose server to start.</param>
    /// <param name="readyTimeout">How long to wait for it, including a download.</param>
    /// <param name="input">This server's stdin, read only once the other server is ready.</param>
    /// <param name="output">This server's stdout.</param>
    /// <param name="log">Where the other server's stderr, and why this server answers instead, are written.</param>
    /// <param name="cancellationToken">Stops the other server.</param>
    /// <returns>Its exit code, or <see langword="null"/> when it was not ready in time and this server should answer.</returns>
    public static async Task<int?> RunAsync(
        string version, TimeSpan readyTimeout, Stream input, Stream output, TextWriter log, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(log);
        ProcessStartInfo start = new(DotnetPath()) {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        // --yes skips the download prompt, which nothing here could answer. --verbosity quiet keeps dnx's own
        // messages, such as macOS's note that it skips package signature verification, off the relayed stdout.
        start.ArgumentList.Add("dnx");
        start.ArgumentList.Add("--yes");
        start.ArgumentList.Add("--verbosity");
        start.ArgumentList.Add("quiet");
        start.ArgumentList.Add($"{ToolPackageId}@{version}");
        start.Environment[NoHandoffVariable] = "1";

        using Process child = new() { StartInfo = start };
        await log.WriteLineAsync($"Starting the guidance server for {ResolvedVersionFinder.PackageId} {version}; the first start downloads it.").ConfigureAwait(false);

        try
        {
            child.Start();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            await log.WriteLineAsync($"Serving here: could not start dotnet dnx: {ex.Message}").ConfigureAwait(false);
            return null;
        }

        using CancellationTokenSource readyWait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        readyWait.CancelAfter(readyTimeout);

        if (!await WaitForReadyAsync(child.StandardError, log, readyWait.Token).ConfigureAwait(false))
        {
            Stop(child);
            cancellationToken.ThrowIfCancellationRequested();
            string why = readyWait.IsCancellationRequested ? $"within {readyTimeout}" : "(dnx's output is above)";
            await log.WriteLineAsync($"Serving here: the guidance server for {ResolvedVersionFinder.PackageId} {version} did not start {why}, "
                + "so this server answers and reports that version's documentation pages missing. Restart to retry; a finished download stays cached.")
                .ConfigureAwait(false);
            return null;
        }

        Task stderr = RelayLinesAsync(child.StandardError, log, CancellationToken.None);
        Task relayed = RelayAsync(child.StandardOutput.BaseStream, output, cancellationToken);
        _ = RelayInputAsync(input, child.StandardInput, cancellationToken);

        try
        {
            await child.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Stop(child);
            throw;
        }

        await Task.WhenAll(relayed, stderr).ConfigureAwait(false);
        return child.ExitCode;
    }

    // Lines before the ready line are dnx's own output, such as a download, so they go to the log as they come.
    private static async Task<bool> WaitForReadyAsync(StreamReader stderr, TextWriter log, CancellationToken cancellationToken)
    {
        try
        {
            while (await stderr.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                if (line.Trim() == ReadyLine)
                {
                    return true;
                }

                await log.WriteLineAsync(line).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }

        return false;
    }

    private static async Task RelayLinesAsync(StreamReader source, TextWriter log, CancellationToken cancellationToken)
    {
        while (await source.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            await log.WriteLineAsync(line).ConfigureAwait(false);
        }
    }

    private static async Task RelayAsync(Stream source, Stream destination, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[16 * 1024];
        int read;

        while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // The client closing stdin is how a stdio server is told to stop, so the child's stdin closes with it.
    private static async Task RelayInputAsync(Stream source, StreamWriter destination, CancellationToken cancellationToken)
    {
        try
        {
            await RelayAsync(source, destination.BaseStream, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
        finally
        {
            destination.Close();
        }
    }

    private static void Stop(Process child)
    {
        try
        {
            child.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }

    // A tool runs on the dotnet host that started it; otherwise the one on PATH.
    private static string DotnetPath() =>
        Environment.ProcessPath is { } path
            && Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? path
            : "dotnet";

    // A NuGet version, so a value from a restore file can't become another dnx argument.
    [GeneratedRegex(@"^\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex PackageVersion();
}
