// Shared helpers for the guidance server checks: packing the library and the server into a local feed, and copies
// of the consumer sample that restore from it.
import { spawn, spawnSync } from "node:child_process";
import { cpSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { createInterface } from "node:readline";
import { fileURLToPath } from "node:url";

export const here = dirname(fileURLToPath(import.meta.url));
const repository = resolve(here, "../..");
const library = join(repository, "src", "Indicators.csproj");
export const packageId = "FacioQuo.Stock.Indicators";
export const toolId = "FacioQuo.Stock.Indicators.Guidance";

// Local versions no published package uses. The first two are packed with the server; the last is packed
// without it, as a library version that has no server of its own.
export const versions = ["99.0.0-local.1", "99.0.0-local.2"] as const;
export const serverless = "99.0.0-local.3";
// The commit the second version claims, so the two carry different pages' commits, as real releases do.
const secondCommit = "f".repeat(40);
export type Version = (typeof versions)[number];
export const feed = join(here, "feed");
// Packed as a release's notes are, with characters MSBuild and XML treat specially.
export const releaseNotes =
  "### Fixes\n\n- `RSI`; 100% of $(Version), @(Compile) & <T>\n\n### Guidance server\n\n- None";

// Builds the library once and packs it the way the release workflow does, which packs the server beside it,
// into feed/, unless the command line says --no-pack because pack.ts already ran.
export function packLibrary(): void {
  if (process.argv.includes("--no-pack")) {
    return;
  }

  // CI restores the library in locked mode; the pack restores the server in locked mode either way.
  const ci = process.env.CI === "true" ? ["-p:ContinuousIntegrationBuild=true"] : [];
  rmSync(feed, { recursive: true, force: true });
  dotnet(
    repository,
    "build",
    library,
    "--configuration",
    "Release",
    `-p:Version=${versions[0]}`,
    ...ci
  );
  const notes = join(feed, "release-notes.md");
  mkdirSync(feed, { recursive: true });
  writeFileSync(notes, releaseNotes);
  for (const version of versions) {
    dotnet(
      repository,
      "pack",
      library,
      "--no-build",
      "--configuration",
      "Release",
      "--output",
      feed,
      `-p:PackageVersion=${version}`,
      `-p:ReleaseNotesFile=${notes}`,
      ...(version === versions[1] ? [`-p:SourceRevisionId=${secondCommit}`] : []),
      ...ci
    );
  }

  dotnet(
    repository,
    "pack",
    library,
    "--no-build",
    "--configuration",
    "Release",
    "--output",
    feed,
    `-p:PackageVersion=${serverless}`,
    "-p:PackGuidanceTool=false",
    ...ci
  );
}

// A restored copy of the sample at folder, referencing version, restored into a packages folder of its own
// so the local versions never reach the NuGet cache other projects share.
export function sampleCopy(
  folder: string,
  version: string,
  options: { packages?: string; userFeed?: boolean } = {}
): string {
  const { packages = packagesFolder(folder), userFeed = true } = options;
  cpSync(join(here, "sample"), folder, {
    recursive: true,
    filter: (s) => !/[\\/](bin|obj)$/.test(s)
  });
  writeFileSync(join(folder, "Sample.csproj"), sampleProject(version));
  useFeed(folder, packages);
  // The server downloads pages with the person's own NuGet settings, never the project's. A nuget.config in the
  // packages folder stands in for those.
  if (userFeed) {
    useFeed(packages, packages);
  }

  // --packages wins over a NUGET_PACKAGES set on the machine, which would beat the copy's nuget.config.
  dotnet(folder, "restore", "--packages", packages);
  return folder;
}

// The packages folder a copy restores into unless it names another.
export function packagesFolder(folder: string): string {
  return `${folder}-packages`;
}

// The server loads packages only from NuGet's global packages folder, so a check that starts it names the
// copy's packages folder as that, the way a person whose restore uses another folder sets NUGET_PACKAGES.
// Signature verification is off, as it is by default on macOS, where dnx then notes on stdout that it skips
// it, so every runner checks that a download the server makes keeps that note out of the session.
export function trusting(
  packages: string,
  env: NodeJS.ProcessEnv = process.env
): NodeJS.ProcessEnv {
  return { ...env, NUGET_PACKAGES: packages, DOTNET_NUGET_SIGNATURE_VERIFICATION: "false" };
}

// Points a copy at the local feed for the library and the server, and at nuget.org for the rest.
export function useFeed(folder: string, packages: string): void {
  mkdirSync(packages, { recursive: true });
  writeFileSync(
    join(folder, "nuget.config"),
    `<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config><add key="globalPackagesFolder" value="${packages}" /></config>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="local" value="${feed}" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="local">
      <package pattern="${packageId}" />
      <package pattern="${toolId}" />
    </packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
`
  );
}

function sampleProject(version: string): string {
  return `<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="${packageId}" Version="[${version}]" />
  </ItemGroup>

</Project>
`;
}

// Reads the sample's .mcp.json the way its clients do, starting the server in the project folder. The entry runs
// the latest release; a check names the version to run, as a person pins one, since the local versions are prereleases.
export function launch(folder: string, version: string, extra: string[] = []): Launch {
  const config = JSON.parse(readFileSync(join(folder, ".mcp.json"), "utf8")) as McpConfig;
  const server = config.mcpServers["stock-indicators-guidance"];
  if (server === undefined) {
    throw new Error(`${folder}/.mcp.json has no stock-indicators-guidance entry`);
  }

  return dnx(
    {
      command: server.command,
      args: server.args,
      cwd: folder,
      env: trusting(packagesFolder(folder))
    },
    version,
    extra
  );
}

// The entry with the server's version named and extra arguments for the server.
export function dnx(entry: Launch, version: string, extra: string[] = []): Launch {
  const args = entry.args.map((arg) => (arg === toolId ? `${toolId}@${version}` : arg));
  if (!args.includes(`${toolId}@${version}`)) {
    throw new Error(`the entry does not run ${toolId}: ${JSON.stringify(entry.args)}`);
  }

  return { ...entry, args: [...args, ...extra] };
}

export function dotnet(cwd: string, ...args: string[]): string {
  const result = spawnSync("dotnet", [...args, "--nologo", "-v", "q"], { cwd, encoding: "utf8" });
  if (result.status !== 0) {
    throw new Error(
      `dotnet ${args.join(" ")} failed in ${cwd} (exit ${String(result.status ?? result.error?.message)}):\n${result.stdout}${result.stderr}`
    );
  }

  return result.stdout;
}

// What dnx writes to stdout on a download when NuGet signature verification is off, as on macOS by default.
const dnxSkipsVerification = "Skipping NuGet package signature verification.";

export type Call = [string, Record<string, unknown>];
interface McpConfig {
  mcpServers: Record<string, { command: string; args: string[] } | undefined>;
}
interface ServerInfo {
  name: string;
  version: string;
}
interface JsonRpcMessage {
  jsonrpc?: string;
  id?: number;
  result?: { serverInfo?: ServerInfo; isError?: boolean; content?: { text?: string }[] };
}
export interface Launch {
  command: string;
  args: string[];
  cwd: string;
  env?: NodeJS.ProcessEnv;
}
export interface ToolResult {
  isError: boolean;
  text: string;
}

// Starts the server, initializes, makes each tool call in order, then closes stdin and expects a clean
// exit. Resolves to each call's text and error flag, and hands the server's name and version to onInitialize.
export function session<const C extends readonly Call[]>(
  { command, args, cwd, env }: Launch,
  calls: C,
  onInitialize?: (serverInfo: ServerInfo) => void
): Promise<{ [K in keyof C]: ToolResult }> {
  return new Promise((resolve, reject) => {
    const server = spawn(command, args, { cwd, env, stdio: ["pipe", "pipe", "pipe"] });
    const results: ToolResult[] = [];
    let output = "";
    // The server logs to stderr, so its tail names the cause when it fails to start.
    const fail = (message: string) => {
      clearTimeout(timer);
      server.kill();
      const tail = output.trim().split("\n").slice(-10).join("\n");
      reject(new Error(tail ? `${message}\n${tail}` : message));
    };
    const timer = setTimeout(() => {
      fail("no answer within 90 seconds");
    }, 90_000);
    const send = (message: object) => server.stdin.write(`${JSON.stringify(message)}\n`);

    server.on("error", (error) => {
      fail(error.message);
    });
    // A server that exits at startup closes stdin before initialize is written; 'close' then reports why.
    server.stdin.on("error", (error: NodeJS.ErrnoException) => {
      if (error.code !== "EPIPE") {
        fail(`could not write to the server: ${error.message}`);
      }
    });
    server.stderr.setEncoding("utf8").on("data", (chunk: string) => {
      output += chunk;
    });
    // 'close' waits for stdio to end, so the stderr tail is complete when the server dies at startup.
    server.on("close", (code) => {
      clearTimeout(timer);
      if (code === 0 && results.length === calls.length) {
        // One result per call, in order, so the array has the calls' shape.
        resolve(results as { [K in keyof C]: ToolResult });
      } else {
        fail(
          `exited with ${String(code)} after ${String(results.length)} of ${String(calls.length)} calls`
        );
      }
    });

    let hostNotes = 0;
    createInterface({ input: server.stdout }).on("line", (line) => {
      let message: JsonRpcMessage | undefined;
      try {
        message = JSON.parse(line) as JsonRpcMessage;
      } catch {
        message = undefined;
      }

      // The client's own dnx writes this note to stdout when it downloads the server with verification off,
      // before the server runs, and clients skip the line; it can come once, ahead of every answer.
      if (line === dnxSkipsVerification && results.length === 0 && hostNotes++ === 0) {
        return;
      }

      if (message?.jsonrpc !== "2.0") {
        fail(`stdout carried a non-JSON-RPC line: ${line}`);
        return;
      }

      if (message.id === 0) {
        const info = message.result?.serverInfo;
        if (info?.name !== "stock-indicators-guidance") {
          fail(`initialize answered ${JSON.stringify(message)}`);
          return;
        }

        onInitialize?.(info);

        send({ jsonrpc: "2.0", method: "notifications/initialized" });
      } else {
        results.push({
          isError: message.result?.isError === true,
          text: message.result?.content?.[0]?.text ?? JSON.stringify(message)
        });
      }

      const next = calls[results.length];
      if (next) {
        send({
          jsonrpc: "2.0",
          id: results.length + 1,
          method: "tools/call",
          params: { name: next[0], arguments: next[1] }
        });
      } else {
        server.stdin.end();
      }
    });

    send({
      jsonrpc: "2.0",
      id: 0,
      method: "initialize",
      params: {
        protocolVersion: "2025-06-18",
        capabilities: {},
        clientInfo: { name: "smoke", version: "1" }
      }
    });
  });
}
