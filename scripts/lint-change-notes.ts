// Checks the waiting change notes against the structure and limits in .changes/AGENTS.md, in the text Changie makes from them.
import { spawnSync } from "node:child_process";
import { readdirSync } from "node:fs";

const limits: Record<string, number> = {
  "Major changes": 500,
  "Breaking changes": 500,
  "Breaking changes in experimental features": 500
};
const defaultLimit = 250;

if (!readdirSync(".changes/unreleased").some((name) => name.endsWith(".yaml"))) process.exit(0);

// Windows runs Changie's .cmd shim only through a shell.
const batch = spawnSync("changie batch auto --dry-run", { encoding: "utf8", shell: true });
if (batch.error || batch.status !== 0) {
  console.error(`lint:notes could not run changie: ${batch.error?.message ?? batch.stderr}`);
  process.exit(1);
}

let kind = "";
const notes: { kind: string; body: string }[] = [];
for (const line of batch.stdout.split(/\r?\n/)) {
  const last = notes.at(-1);
  if (line.startsWith("### ")) kind = line.slice(4);
  else if (line.startsWith("- ")) notes.push({ kind, body: line.slice(2) });
  else if (last && line.trim()) last.body += `\n${line}`; // a body can have several lines
}

let failed = false;
for (const { kind, body } of notes) {
  const text = body.replace(/ \(#\d+(, #\d+)*\)(?=\.?$)/, "");
  const limit = limits[kind] ?? defaultLimit;
  const problems: string[] = [];
  if (text.length > limit)
    problems.push(`is ${String(text.length)} characters, over the limit of ${String(limit)}`);
  if (!text.startsWith("**")) problems.push("doesn't open with what it affects, in bold");
  if (kind === "Fixes" && !/\bNow\b/.test(text)) problems.push('has no "Now" sentence');

  for (const problem of problems) {
    failed = true;
    console.error(`${kind}: a note ${problem}:\n  ${text}\n`);
  }
}

if (failed) {
  console.error("See .changes/AGENTS.md for the structure of each kind.");
  process.exit(1);
}
