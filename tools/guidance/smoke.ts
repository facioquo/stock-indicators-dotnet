// Checks the guidance server end to end from the packages this repository packs, the way a consumer meets it:
//
//   node tools/guidance/smoke.ts
//
// 1. dnx starts the server exactly as the sample's .mcp.json says, and initialize plus each
//    tool answers for the project's version from the pages packed with that version's server, guide pages included.
// 2. A server of another version answers itself, from the pages in the package released with the project's version.
// 3. With --no-handoff, that server downloads no pages and says so.
// 4. When the project's version has no server package, the server answers and reports the pages missing.
// 5. When only the project's nuget.config names the feed that has the pages, the server doesn't download from it.
// 6. Over a workspace whose projects resolve two versions, the server asks for a project, then answers each
//    one from its own version's pages.
// 7. With the network blocked, a server already downloaded answers from its packed pages, and still reports
//    a page that version lacks as missing.
//
// Packs into tools/guidance/feed/ first. Needs `dotnet` on PATH and network access to nuget.org.
import { mkdtempSync, realpathSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import {
  launch,
  packLibrary,
  sampleCopy,
  serverless,
  session,
  toolId,
  trusting,
  useFeed,
  type Call,
  type Launch,
  type Version,
  versions
} from "./common.ts";

// The long form of the path, as the server reports it: on Windows, tmpdir() can be an 8.3 short path.
const scratch = realpathSync.native(mkdtempSync(join(tmpdir(), "guidance-smoke-")));
const [first, second] = versions;
let failed = false;

try {
  packLibrary();

  const copy = sampleCopy(join(scratch, "sample"), first);
  await step(`.mcp.json: initialize and each tool answer for ${first}`, () =>
    everyTool(launch(copy, first), first, first)
  );

  // Copies of their own, since each step depends on which server packages are already downloaded.
  const fresh = sampleCopy(join(scratch, "fresh"), first);
  await step(
    `a ${second} server with --no-handoff downloads no pages for a ${first} project`,
    async () => {
      let reported = "";
      const [about] = await session(
        launch(fresh, second, ["--no-handoff"]),
        [["get_library_version", {}]],
        (info) => {
          reported = info.version;
        }
      );
      assert(reported === second, `the server reported ${reported}`);
      assert(
        !about.isError && about.text.includes(`resolves FacioQuo.Stock.Indicators ${first}`),
        about.text
      );
      assert(about.text.includes("was told not to download"), about.text);
    }
  );

  await step(`a ${second} server answers a ${first} project from ${first}'s own pages`, () =>
    everyTool(launch(fresh, second), second, first)
  );

  await step(
    `a ${serverless} project, a version without a server: the ${second} server reports its pages missing`,
    async () => {
      const project = sampleCopy(join(scratch, "serverless"), serverless);
      let reported = "";
      const [about] = await session(
        launch(project, second),
        [["get_library_version", {}]],
        (info) => {
          reported = info.version;
        }
      );
      assert(reported === second, `the server reported ${reported}`);
      assert(
        !about.isError && about.text.includes(`resolves FacioQuo.Stock.Indicators ${serverless}`),
        about.text
      );
      assert(about.text.includes("could not be downloaded"), about.text);
    }
  );

  await step(
    "a feed only the project's nuget.config names: the server never downloads pages from it",
    async () => {
      const project = sampleCopy(join(scratch, "planted"), first, { userFeed: false });
      const [about] = await session(launch(project, second), [["get_library_version", {}]]);
      assert(!about.isError && about.text.includes("could not be downloaded"), about.text);
    }
  );

  await step(
    `a workspace on ${first} and ${second}: the server asks for a project, then answers from its version's pages`,
    async () => {
      const workspace = join(scratch, "mixed");
      const packages = join(scratch, "mixed-packages");
      sampleCopy(join(workspace, "Legacy"), first, { packages });
      const app = sampleCopy(join(workspace, "App"), second, { packages });
      // As a .mcp.json at the workspace root would start it.
      useFeed(workspace, packages);
      const entry: Launch = { ...launch(app, second), cwd: workspace, env: trusting(packages) };
      let reported = "";
      const [mixed, legacy] = await session(
        entry,
        [
          ["find_indicators", { query: "RSI" }],
          ["get_library_version", { project: "Legacy" }]
        ],
        (info) => {
          reported = info.version;
        }
      );
      assert(reported === second, `the server reported ${reported}`);
      assert(
        mixed.isError && mixed.text.includes("Pass `project` naming one of these projects"),
        mixed.text
      );
      assert(
        !legacy.isError && legacy.text.includes(`resolves FacioQuo.Stock.Indicators ${first}`),
        legacy.text
      );
      assert(legacy.text.includes(`packed with ${toolId} ${first}`), legacy.text);
    }
  );

  await step(
    "network blocked: the packed pages answer, and a page the version lacks stays missing",
    async () => {
      // A proxy nobody listens on: any HTTP request the server or dnx made would fail at once.
      const entry = launch(copy, first);
      const offline = Object.fromEntries(
        Object.entries(entry.env ?? {}).filter(([key]) => !/^(https?|all|no)_proxy$/i.test(key))
      );
      Object.assign(offline, {
        HTTPS_PROXY: "http://127.0.0.1:9",
        https_proxy: "http://127.0.0.1:9",
        HTTP_PROXY: "http://127.0.0.1:9",
        http_proxy: "http://127.0.0.1:9"
      });
      const ids = ["RSI", "STOCH", "MACD"];
      const answers = await session(
        { ...entry, env: offline },
        [...ids, "RENKO-ATR"].map((id): Call => ["describe_indicator", { id }])
      );
      const missing = answers.pop();

      for (const [i, { isError, text }] of answers.entries()) {
        const id = ids[i] ?? String(i);
        assert(
          !isError && /## Examples\n\n### Series\n\n```csharp/.test(text),
          `${id} has no packed examples:\n${text}`
        );
        assert(
          text.includes("packed with this server") && !text.includes("could not be read"),
          `${id} does not answer from the packed pages:\n${text}`
        );
      }

      assert(
        missing !== undefined &&
          /## Examples\n\nMissing from this version's source/.test(missing.text),
        `RENKO-ATR examples are not reported missing:\n${missing?.text ?? "no answer"}`
      );
      return `${ids.join(", ")} from packed pages`;
    }
  );
} catch (error) {
  console.log(`FAIL ${error instanceof Error ? error.message : String(error)}`);
  failed = true;
} finally {
  rmSync(scratch, { recursive: true, force: true });
}

process.exit(failed ? 1 : 0);

// Initializes, then calls each tool; the server must report the expected version and answer for the project's.
async function everyTool(entry: Launch, server: Version, version: Version): Promise<string> {
  let reported = "";
  const [about, found, described, guides, guide] = await session(
    entry,
    [
      ["get_library_version", {}],
      ["find_indicators", { query: "RSI" }],
      ["describe_indicator", { id: "RSI" }],
      ["read_guide", {}],
      ["read_guide", { page: "guide/getting-started" }]
    ],
    (info) => {
      reported = info.version;
    }
  );
  assert(reported === server, `the server reported ${reported}, not ${server}`);
  assert(
    !about.isError && about.text.includes(`resolves FacioQuo.Stock.Indicators ${version}`),
    about.text
  );
  const origin =
    server === version ? "packed with this server" : `packed with ${toolId} ${version}`;
  assert(about.text.includes(origin), about.text);
  assert(!found.isError && found.text.includes("- RSI:"), found.text);
  assert(
    !described.isError &&
      described.text.startsWith(`# RSI in FacioQuo.Stock.Indicators ${version}`),
    described.text
  );
  assert(
    !guides.isError &&
      guides.text.includes("- guide/styles/stream: ") &&
      guides.text.includes(origin),
    guides.text
  );
  // The page's shared prompt arrives inlined, not as the site's include line.
  assert(
    !guide.isError &&
      guide.text.startsWith("# Getting started") &&
      !guide.text.includes("@include"),
    guide.text
  );
  return `server ${reported}`;
}

async function step(label: string, check: () => Promise<unknown>): Promise<void> {
  try {
    const detail = await check();
    console.log(`ok ${label}${typeof detail === "string" ? `: ${detail}` : ""}`);
  } catch (error) {
    console.log(`FAIL ${label}: ${error instanceof Error ? error.message : String(error)}`);
    failed = true;
  }
}

function assert(condition: unknown, message: string): asserts condition {
  if (!condition) {
    throw new Error(message);
  }
}
