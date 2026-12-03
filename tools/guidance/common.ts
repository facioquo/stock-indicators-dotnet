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
export type Version = (typeof versions)[number];
export const feed = join(here, "feed");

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
  options: { packages?: string } = {}
): string {
  const { packages = packagesFolder(folder) } = options;
  cpSync(join(here, "sample"), folder, {
    recursive: true,
    filter: (s) => !/[\\/](bin|obj)$/.test(s)
  });
  writeFileSync(join(folder, "Sample.csproj"), sampleProject(version));
  useFeed(folder, packages);
  dotnet(folder, "restore");
  return folder;
}

// The packages folder a copy restores into unless it names another.
export function packagesFolder(folder: string): string {
  return `${folder}-packages`;
}

// The server loads packages only from NuGet's global packages folder, so a check that starts it names the
// copy's packages folder as that, the way a person whose restore uses another folder sets NUGET_PACKAGES.
export function trusting(
  packages: string,
  env: NodeJS.ProcessEnv = process.env
): NodeJS.ProcessEnv {
  return { ...env, NUGET_PACKAGES: packages };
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

// Reads each client's configuration the way that client does: Claude Code starts the server in the project
// folder, and VS Code expands ${workspaceFolder} and starts it in the entry's cwd, by default the workspace
// folder. The entries run the latest release; a check names the version to run, as a person pins one, since
// the local versions are prereleases.
export function launches(
  folder: string,
  version: string,
  extra: string[] = []
): [[string, Launch], [string, Launch]] {
  const read = (file: string, key: string): McpEntry => {
    const config = JSON.parse(readFileSync(join(folder, file), "utf8")) as Record<
      string,
      Record<string, McpEntry | undefined> | undefined
    >;
    const server = config[key]?.["stock-indicators-guidance"];
    if (server === undefined) {
      throw new Error(`${folder}/${file} has no stock-indicators-guidance entry`);
    }

    return server;
  };
  const claude = read(".mcp.json", "mcpServers");
  const vscode = read(".vscode/mcp.json", "servers");
  const expand = (value: string): string => value.replaceAll("${workspaceFolder}", folder);
  const env = trusting(packagesFolder(folder));
  return [
    [
      ".mcp.json",
      dnx({ command: claude.command, args: claude.args, cwd: folder, env }, version, extra)
    ],
    [
      ".vscode/mcp.json",
      dnx(
        {
          command: vscode.command,
          args: vscode.args.map(expand),
          cwd: expand(vscode.cwd ?? "${workspaceFolder}"),
          env
        },
        version,
        extra
      )
    ]
  ];
}

// The entry with the server's version named and extra arguments for the server; on Windows, dnx is a
// .cmd script that a process can't start without a shell, so it runs as `dotnet dnx`.
export function dnx(entry: Launch, version: string, extra: string[] = []): Launch {
  const args = entry.args.map((arg) => (arg === toolId ? `${toolId}@${version}` : arg));
  if (!args.includes(`${toolId}@${version}`)) {
    throw new Error(`the entry does not run ${toolId}: ${JSON.stringify(entry.args)}`);
  }

  return entry.command === "dnx" && process.platform === "win32"
    ? { ...entry, command: "dotnet", args: ["dnx", ...args, ...extra] }
    : { ...entry, args: [...args, ...extra] };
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

export type Call = [string, Record<string, unknown>];
interface McpEntry {
  command: string;
  args: string[];
  cwd?: string;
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

    createInterface({ input: server.stdout }).on("line", (line) => {
      let message: JsonRpcMessage | undefined;
      try {
        message = JSON.parse(line) as JsonRpcMessage;
      } catch {
        message = undefined;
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
