// Checks the packages pack.ts packs the way a release does:
//
//   node tools/guidance/verify-package.ts <library.nupkg> <server.nupkg> <version> <commit>
//
// - the library package carries the library alone: its lib/ assemblies and docs, plus root files
// - the server package's server starts and reports the package version as its own
// - its docs/source.json names the commit the package was built from
// - its .mcp/server.json and README agree with the package, as the MCP Registry requires
// - both packages carry the release notes they were packed with
// - the server package's size, with a warning above the 1 MB guideline, which never fails the check
//
// Needs `dotnet` and `unzip` on PATH.
import { spawnSync } from "node:child_process";
import { mkdtempSync, readFileSync, rmSync, statSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { packageId, releaseNotes, session, toolId } from "./common.ts";

// A guideline, not a limit: a larger package that serves users better is fine, so going over only warns.
const guideline = 1024 * 1024;
const [library, server, version, commit] = process.argv.slice(2);
if (!library || !server || !version || !commit) {
  throw new Error("usage: verify-package.ts <library.nupkg> <server.nupkg> <version> <commit>");
}

const problems: string[] = [];
const scratch = mkdtempSync(join(tmpdir(), "guidance-verify-"));

try {
  const listing = spawnSync("unzip", ["-Z1", library], { encoding: "utf8" });
  if (listing.status !== 0) {
    throw new Error(`unzip failed: ${listing.stderr}`);
  }

  // Anything in a folder other than lib/ and NuGet's own package metadata is more than the library.
  const extra = listing.stdout
    .split(/\r?\n/)
    .filter((entry) => entry.includes("/") && !/^(lib|_rels|package)\//.test(entry));
  if (extra.length > 0) {
    problems.push(
      `the library package carries more than the library: ${extra.slice(0, 5).join(", ")}`
    );
  }

  const unzip = spawnSync("unzip", ["-q", server, "-d", scratch], { encoding: "utf8" });
  if (unzip.status !== 0) {
    throw new Error(`unzip failed: ${unzip.stderr}`);
  }

  const folder = join(scratch, "tools", "net10.0", "any");
  let reported = "";
  await session(
    {
      command: "dotnet",
      args: ["exec", join(folder, "stock-indicators-guidance.dll"), "--no-handoff"],
      cwd: scratch
    },
    [],
    (info) => {
      reported = info.version;
    }
  );
  if (reported !== version) {
    problems.push(`the server reports version ${reported}, not ${version}`);
  }

  const source = JSON.parse(readFileSync(join(folder, "docs", "source.json"), "utf8")) as {
    commit?: string;
  };
  if (source.commit !== commit) {
    problems.push(`docs/source.json names commit ${source.commit ?? "none"}, not ${commit}`);
  }

  // The MCP Registry accepts an entry only when its version and name match the package and its README.
  const entry = JSON.parse(readFileSync(join(scratch, ".mcp", "server.json"), "utf8")) as {
    name: string;
    version: string;
    packages: { version: string }[];
  };
  const versions = [entry.version, ...entry.packages.map((p) => p.version)];
  if (versions.some((v) => v !== version)) {
    problems.push(
      `.mcp/server.json names version ${entry.version} and package versions ${versions.slice(1).join(", ")}; each should be ${version}`
    );
  }

  if (!readFileSync(join(scratch, "README.md"), "utf8").includes(`mcp-name: ${entry.name} `)) {
    problems.push(`the README does not name the registry entry ${entry.name}`);
  }

  for (const [nupkg, id] of [
    [library, packageId],
    [server, toolId]
  ] as const) {
    const nuspec = spawnSync("unzip", ["-p", nupkg, `${id}.nuspec`], { encoding: "utf8" }).stdout;
    const notes = /<releaseNotes>([\s\S]*)<\/releaseNotes>/.exec(nuspec)?.[1] ?? "none";
    const text = notes.replaceAll("&lt;", "<").replaceAll("&gt;", ">").replaceAll("&amp;", "&");
    if (text !== releaseNotes) {
      problems.push(`${id} carries other release notes than it was packed with: ${text}`);
    }
  }

  const size = statSync(server).size;
  const line = `the server package is ${kb(size)} (guideline ${kb(guideline)})`;
  console.log(size > guideline ? `WARN ${line}` : `ok ${line}`);
} finally {
  rmSync(scratch, { recursive: true, force: true });
}

for (const problem of problems) {
  console.log(`FAIL ${problem}`);
}

if (problems.length === 0) {
  console.log(
    `ok the library package carries the library alone, and the server starts as ${version} with pages from ${commit.slice(0, 7)}`
  );
}

process.exitCode = problems.length === 0 ? 0 : 1;

function kb(bytes: number): string {
  return `${(bytes / 1024).toFixed(0)} KB`;
}
