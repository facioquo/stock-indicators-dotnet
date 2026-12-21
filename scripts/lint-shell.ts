// Runs ShellCheck over every shell script git tracks or would track, so
// `pnpm run lint:sh` needs no POSIX `find` and runs the same under cmd.exe.
import { spawnSync } from "node:child_process";
import { existsSync } from "node:fs";

const listed = spawnSync(
  "git",
  ["ls-files", "--cached", "--others", "--exclude-standard", "-z", "--", "*.sh"],
  { encoding: "utf8" }
);
if (listed.error) {
  console.error(`lint:sh could not run git: ${listed.error.message}`);
  process.exit(1);
}
if (listed.status !== 0) {
  process.stderr.write(listed.stderr);
  process.exit(listed.status ?? 1);
}

// A script deleted or renamed but not yet staged is still listed.
const scripts = [...new Set(listed.stdout.split("\0").filter(Boolean))].filter((path) =>
  existsSync(path)
);
if (scripts.length === 0) process.exit(0);
const checked = spawnSync("shellcheck", ["-x", "-P", "SCRIPTDIR", ...scripts], {
  stdio: "inherit"
});
if (checked.error) {
  console.error(`lint:sh could not run shellcheck: ${checked.error.message}`);
  process.exit(1);
}
process.exit(checked.status ?? 1);
