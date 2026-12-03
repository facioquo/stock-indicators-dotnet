// Checks the guidance server end to end from the packages this repository packs, the way a consumer meets it:
//
//   node tools/guidance/smoke.ts
//
// 1. dnx starts the server exactly as the sample's .mcp.json and .vscode/mcp.json say, and initialize plus each
//    tool answers for the project's version from the pages packed with that version's server, guide pages included.
// 2. A server of another version hands the session to the server released with the project's version.
// 3. With --no-handoff, that server answers itself.
// 4. When the project's version has no server, the server answers itself.
//    The local versions share one commit, so their pages match; the server's tests cover pages of another commit.
// 5. Over a workspace whose projects resolve two versions, the server answers itself and asks for a project.
// 6. With the network blocked, a server already downloaded answers from its packed pages, and still reports
//    a page that version lacks as missing.
//
// Packs into tools/guidance/feed/ first. Needs `dotnet` on PATH and network access to nuget.org.
import { mkdtempSync, realpathSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import {
  launches,
  packLibrary,
  sampleCopy,
  serverless,
  session,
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
  for (const [file, entry] of launches(copy, first)) {
    await step(`${file}: initialize and each tool answer for ${first}`, () =>
      everyTool(entry, first, first)
    );
  }

  await step(`a ${second} server hands a ${first} project to the ${first} server`, () =>
    everyTool(launches(copy, second)[0][1], first, first)
  );

  await step(`a ${second} server with --no-handoff answers a ${first} project itself`, async () => {
    let reported = "";
    const [about] = await session(
      launches(copy, second, ["--no-handoff"])[0][1],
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
  });

  await step(
    `a ${serverless} project, a version without a server: the ${second} server answers itself`,
    async () => {
      const project = sampleCopy(join(scratch, "serverless"), serverless);
      let reported = "";
      const [about] = await session(
        launches(project, second)[0][1],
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
    }
  );

  await step(
    `a workspace on ${first} and ${second}: the server answers itself and asks for a project`,
    async () => {
      const workspace = join(scratch, "mixed");
      const packages = join(scratch, "mixed-packages");
      sampleCopy(join(workspace, "Legacy"), first, { packages });
      const app = sampleCopy(join(workspace, "App"), second, { packages });
      // As a .mcp.json at the workspace root would start it.
      useFeed(workspace, packages);
      const entry: Launch = {
        ...launches(app, second)[0][1],
        cwd: workspace,
        env: trusting(packages)
      };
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
    }
  );

  await step(
    "network blocked: the packed pages answer, and a page the version lacks stays missing",
    async () => {
      // A proxy nobody listens on: any HTTP request the server or dnx made would fail at once.
      const entry = launches(copy, first)[0][1];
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
          !isError && /## Examples\n\n```csharp/.test(text),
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
  assert(
    about.text.includes("packed with this server") && !about.text.includes("another release"),
    about.text
  );
  assert(!found.isError && found.text.includes("- RSI:"), found.text);
  assert(
    !described.isError &&
      described.text.startsWith(`# RSI in FacioQuo.Stock.Indicators ${version}`),
    described.text
  );
  assert(
    !guides.isError &&
      guides.text.includes("- guide/styles/stream: ") &&
      guides.text.includes("packed with this server"),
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
