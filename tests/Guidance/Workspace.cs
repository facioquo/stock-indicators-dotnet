using System.Text.Json;

namespace FacioQuo.Stock.Indicators.Guidance.Tests;

/// <summary>A temporary workspace of restored projects that resolve real, downloaded library versions.</summary>
internal sealed class Workspace : IDisposable
{
    internal string Root { get; } = Directory.CreateTempSubdirectory("guidance-workspace-").FullName;

    // Writes {name}/{name}.csproj and restore assets resolving that version from a packages folder, the test's own by default.
    internal string AddProject(string name, string version, string? packagesRoot = null)
    {
        string folder = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.Combine(folder, "obj"));
        File.WriteAllText(Path.Combine(folder, $"{name}.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");

        string packages = JsonEncodedText.Encode(packagesRoot ?? TwoVersions.PackageRoot).ToString();
        File.WriteAllText(Path.Combine(folder, "obj", "project.assets.json"), $$"""
            {
              "targets": { "net10.0": { "FacioQuo.Stock.Indicators/{{version}}": { "type": "package" } } },
              "libraries": { "FacioQuo.Stock.Indicators/{{version}}": { "type": "package", "path": "facioquo.stock.indicators/{{version}}" } },
              "packageFolders": { "{{packages}}": {} },
              "project": {
                "frameworks": {
                  "net10.0": { "dependencies": { "FacioQuo.Stock.Indicators": { "target": "Package", "version": "[{{version}}, )" } } }
                }
              }
            }
            """);

        return folder;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
