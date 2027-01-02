using System.Diagnostics;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>
/// Downloads a release's guidance package with <c>dotnet package download</c>, from the NuGet sources the person's own
/// restore uses, without running anything in it.
/// </summary>
/// <param name="log">Where the command's output goes; never stdout, which carries the protocol.</param>
/// <param name="limit">How long a download may take.</param>
internal sealed class PackageDownloader(TextWriter log, TimeSpan limit)
{
    /// <inheritdoc cref="PagesDownload"/>
    public async Task<bool> DownloadAsync(string version, string packagesFolder, CancellationToken cancellationToken)
    {
        ProcessStartInfo start = new(DotnetPath()) {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        // Without --prerelease, the command doesn't find a prerelease even when it is named.
        foreach (string argument in (string[])["package", "download", $"{ReleasedContent.PackageId}@{version}", "--prerelease", "--output", packagesFolder, "--verbosity", "quiet"])
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = new() { StartInfo = start };
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(limit);
        await log.WriteLineAsync($"Downloading {ReleasedContent.PackageId} {version} for its documentation pages.").ConfigureAwait(false);

        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            await log.WriteLineAsync($"Could not start dotnet package download: {ex.Message}").ConfigureAwait(false);
            return false;
        }

        try
        {
            // A prompt would wait on an answer nobody can give.
            process.StandardInput.Close();
            string[] output = await Task.WhenAll(
                process.StandardOutput.ReadToEndAsync(timeout.Token),
                process.StandardError.ReadToEndAsync(timeout.Token)).ConfigureAwait(false);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                await log.WriteLineAsync($"{ReleasedContent.PackageId} {version} could not be downloaded: {string.Concat(output).Trim()}").ConfigureAwait(false);
            }

            return process.ExitCode == 0;
        }
        catch (OperationCanceledException)
        {
            Stop(process);
            await log.WriteLineAsync($"The download of {ReleasedContent.PackageId} {version} was stopped before it finished.").ConfigureAwait(false);
            return false;
        }
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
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
}
