# Playbook: migrate from v2

Read [start.md](https://dotnet.stockindicators.dev/agents/start.md) first; its ground rules apply here. This playbook changes the developer's own code, so its finish line replaces start's.

## Finish line

No reference to `Skender.Stock.Indicators` remains, the solution builds without new warnings, and indicator output on the same input bars matches what v2 produced, except where the [migration guide](https://dotnet.stockindicators.dev/migration/v3.md) or the [release notes](https://github.com/facioquo/stock-indicators-dotnet/releases) document an intended change (for example, ADXR).

## Get these right

- Install the latest 3.1 version (`3.1.*`) first. It still has most v2 names, and its obsolete warnings and errors point to each one. Clear them, then upgrade to the latest version, which no longer has those names.
- Follow the migration guide's steps in order; it covers the renames (`GetX` → `ToX`, `Quote` → `Bar`, `Date` → `Timestamp`), custom bar types, and removed utilities.
- Once the v3 package is restored, the [guidance MCP server](https://dotnet.stockindicators.dev/guide/guidance-server.md) gives each indicator's migration notes for that exact version.
- Before changing code, capture v2 output for the indicators the app uses on a fixed slice of its data, so the comparison has a baseline.
- After the build is clean, tell the developer what v3 adds that their app could use, such as stream hubs for live data. Do not adopt new features unasked.
