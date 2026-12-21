// Runs ShellCheck over every shell script git tracks or would track, so
// `pnpm run lint:sh` needs no POSIX `find` and runs the same under cmd.exe.
import { spawnSync } from "node:child_process";

const listed = spawnSync(
  "git",
  ["ls-files", "--cached", "--others", "--exclude-standard", "-z", "--", "*.sh"],
  { encoding: "utf8" }
);
if (listed.status !== 0) {
  process.stderr.write(listed.stderr);
  process.exit(listed.status ?? 1);
}

const scripts = [...new Set(listed.stdout.split("\0").filter(Boolean))];
const checked = spawnSync("shellcheck", ["-S", "warning", ...scripts], {
  stdio: "inherit"
});
if (checked.error) {
  console.error(`lint:sh could not run shellcheck: ${checked.error.message}`);
  process.exit(1);
}
process.exit(checked.status ?? 1);
