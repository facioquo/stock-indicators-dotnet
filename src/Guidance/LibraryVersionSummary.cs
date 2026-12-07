namespace FacioQuo.Stock.Indicators.Guidance;

internal static class LibraryVersionSummary
{
    internal static string Write(LibraryVersionReport report)
    {
        if (report.Projects.Count == 0)
        {
            return $"No .NET project was found at {report.SearchPath}: pass a project file, a .sln or .slnx file that lists projects, or a folder that holds them. "
                + "Projects outside the folder the server started in are out of reach: start the server in the repository root.";
        }

        List<string> lines = [];
        List<ProjectResolution> resolved = [.. report.Projects.Where(static p => p.State == RestoreState.Resolved)];

        if (report.Version is { } version)
        {
            lines.Add(resolved.Count == 1
                ? $"{resolved[0].ProjectPath} resolves {ResolvedVersionFinder.PackageId} {version}{Requested(resolved[0])}."
                : $"Every project that uses {ResolvedVersionFinder.PackageId} resolves {version}: {string.Join(", ", resolved.Select(static p => p.ProjectPath))}.");
        }
        else if (report.Versions.Count > 1)
        {
            lines.Add($"Projects resolve different {ResolvedVersionFinder.PackageId} versions, so the answer depends on the project:");
            lines.AddRange(resolved.SelectMany(PerVersionLines));
        }

        foreach (ProjectResolution project in report.Projects.Where(static p => p.State == RestoreState.NotRestored))
        {
            lines.Add($"{project.ProjectPath} has no resolved version in obj/project.assets.json: run `dotnet restore \"{project.ProjectFile}\"` and check that it succeeds. A project that keeps its restore output outside obj/ can't be read.");
        }

        foreach (ProjectResolution project in report.Projects.Where(static p => p.State == RestoreState.Missing))
        {
            lines.Add($"{project.ProjectPath} is listed in the solution but not found at {project.ProjectFile}: fix or remove the entry, or check the path's letter case.");
        }

        foreach (ProjectResolution project in report.Projects.Where(static p => p.State == RestoreState.OutsideWorkspace))
        {
            lines.Add($"{project.ProjectPath} is listed in the solution but sits outside the workspace, so it isn't read: start the server in a folder that holds it.");
        }

        foreach (ProjectResolution project in report.Projects.Where(static p => p.State == RestoreState.NotReferenced))
        {
            lines.Add($"{project.ProjectPath} does not use {ResolvedVersionFinder.PackageId}: to add it, run `dotnet add \"{project.ProjectFile}\" package {ResolvedVersionFinder.PackageId}`.");
        }

        return string.Join('\n', lines);
    }

    private static IEnumerable<string> PerVersionLines(ProjectResolution project) =>
        project.Versions.Count == 1
            ? [$"- {project.ProjectPath}: {project.Versions[0]}{Requested(project)}"]
            : project.Targets.Select(t => $"- {project.ProjectPath} ({t.TargetFramework}): {t.Version}{Requested(t)}");

    private static string Requested(ProjectResolution project) =>
        project.Targets.Count == 0 ? string.Empty : Requested(project.Targets[0]);

    private static string Requested(TargetResolution target) => target switch {
        { RequestedRange: null } => " (through a project or package it references)",
        { CentrallyManaged: true } => $" (requested {target.RequestedRange} in Directory.Packages.props)",
        _ => $" (requested {target.RequestedRange})",
    };
}
