using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>
/// Downloads a release's guidance package with <c>dotnet package download</c>, from the NuGet sources in the
/// person's own settings, without running anything in it.
/// </summary>
/// <param name="log">Where the command's output goes; never stdout, which carries the protocol.</param>
/// <param name="limit">How long a download may take.</param>
/// <param name="dotnet">The dotnet host's full path, or <see langword="null"/> when there is none.</param>
/// <param name="workspace">The folder the server works in, whose files must not choose where the package comes from.</param>
internal sealed class PackageDownloader(TextWriter log, TimeSpan limit, string? dotnet, string workspace)
{
    /// <inheritdoc cref="PagesDownload"/>
    public async Task<bool> DownloadAsync(string version, string packagesFolder, CancellationToken cancellationToken)
    {
        if (ReadsSettingsOf(workspace, packagesFolder))
        {
            await log.WriteLineAsync($"Did not download {ReleasedContent.PackageId} {version}: the packages folder {packagesFolder} is inside this workspace, so NuGet would use the workspace's own settings.").ConfigureAwait(false);
            return false;
        }

        if (dotnet is null)
        {
            await log.WriteLineAsync($"Could not download {ReleasedContent.PackageId} {version}: no dotnet command was found in DOTNET_HOST_PATH, DOTNET_ROOT, or PATH.").ConfigureAwait(false);
            return false;
        }

        ProcessStartInfo command = Command(dotnet, version, packagesFolder);
        Directory.CreateDirectory(command.WorkingDirectory);
        using Process process = new() { StartInfo = command };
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

        // Stopping the command ends the reads below, which may not stop on their own while the pipe is silent.
        CancellationTokenRegistration stop = timeout.Token.Register(() => Stop(process));
        await using ConfiguredAsyncDisposable disposeStop = stop.ConfigureAwait(false);

        try
        {
            // A prompt would wait on an answer nobody can give.
            process.StandardInput.Close();
            string[] output = await Task.WhenAll(
                process.StandardOutput.ReadToEndAsync(timeout.Token),
                process.StandardError.ReadToEndAsync(timeout.Token)).ConfigureAwait(false);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);

            if (timeout.IsCancellationRequested)
            {
                return await StoppedAsync(process, version).ConfigureAwait(false);
            }

            if (process.ExitCode != 0)
            {
                await log.WriteLineAsync($"{ReleasedContent.PackageId} {version} could not be downloaded: {string.Concat(output).Trim()}").ConfigureAwait(false);
            }

            return process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is OperationCanceledException || (ex is IOException && timeout.IsCancellationRequested))
        {
            return await StoppedAsync(process, version).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The download command, started in the packages folder. NuGet reads every nuget.config from the working folder up, so
    /// starting it in the workspace would let a cloned repository choose where a package in the shared cache comes from.
    /// </summary>
    /// <param name="dotnet">The dotnet host's full path.</param>
    /// <param name="version">The version to download.</param>
    /// <param name="packagesFolder">NuGet's global packages folder.</param>
    internal static ProcessStartInfo Command(string dotnet, string version, string packagesFolder)
    {
        string folder = Path.GetFullPath(packagesFolder);

        // Without --prerelease, the command doesn't find a prerelease even when it is named.
        return new(dotnet, ["package", "download", $"{ReleasedContent.PackageId}@{version}", "--prerelease", "--output", folder, "--verbosity", "quiet"]) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
    }

    /// <summary>
    /// Whether NuGet, started in the packages folder, would read settings from the workspace. A workspace that holds the
    /// person's home folder is their own, so it doesn't count.
    /// </summary>
    /// <param name="workspace">The folder the server works in.</param>
    /// <param name="packagesFolder">NuGet's global packages folder.</param>
    internal static bool ReadsSettingsOf(string workspace, string packagesFolder)
    {
        string root = ResolvedVersionFinder.RealPath(workspace);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return (ResolvedVersionFinder.IsWithin(Path.GetFullPath(packagesFolder), Path.GetFullPath(workspace))
                || ResolvedVersionFinder.IsWithin(ResolvedVersionFinder.RealPath(packagesFolder), root))
            && (home.Length == 0 || !ResolvedVersionFinder.IsWithin(ResolvedVersionFinder.RealPath(home), root));
    }

    private async Task<bool> StoppedAsync(Process process, string version)
    {
        // The reads can end before the cancellation reaches the command, so stop it here too before reporting it stopped.
        Stop(process);
        await log.WriteLineAsync($"The download of {ReleasedContent.PackageId} {version} was stopped before it finished.").ConfigureAwait(false);
        return false;
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException)
        {
            // It already exited, or the system won't let it or a process it started be stopped.
        }
    }

    /// <summary>
    /// The full path of the dotnet host that started this tool, or the one the environment names. A bare command name would
    /// run a dotnet file in the workspace, because a process start looks in the current folder before PATH.
    /// </summary>
    /// <param name="processPath">This process's own executable.</param>
    /// <param name="variable">Reads an environment variable.</param>
    internal static string? DotnetPath(string? processPath, Func<string, string?> variable)
    {
        if (processPath is not null && Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return processPath;
        }

        string file = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        IEnumerable<string> folders = (variable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Prepend(variable("DOTNET_ROOT") ?? string.Empty);

        return folders
            .Select(folder => Path.Combine(folder.Trim('"'), file))
            .Prepend(variable("DOTNET_HOST_PATH") ?? string.Empty)
            .FirstOrDefault(static path => Path.IsPathFullyQualified(path) && File.Exists(path));
    }
}
