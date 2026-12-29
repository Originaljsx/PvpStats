# Tests

Run with `dotnet test PvpStats.Tests`. Needs the .NET 10 SDK, but not the game or Dalamud. The project compiles the plugin files that don't depend on either, see `PvpStats.Tests.csproj`. The GitHub workflow runs these before every build.

Skipped tests are known bugs. Remove the `Skip` once fixed.

## Covered

- `Stats`: shields, mitigation, amplification, healing, scoreboard columns and contributions, Actions tab totals, ranks, and the storage formats for replays, limit gauges and medicine kits.
- `Website`: which matches are shared, the upload format, and the API calls.

## Not covered

Needs the game:

- Hooks and packets in `MatchManager` and the match managers, `MemoryService`, `AtkNodeService`, `GameStateService`, and the structs in `Types/ClientStruct`. These can break in a game patch without a test failing.
- What `CrystallineConflictMatchManager` passes to the calculations: hits, statuses and heals, who they're credited to, and how HoT ticks are split.
- `ReplayRecorder` and `LimitGaugeReader`.
- All windows and lists.
- Whether the values in the data files (reductions, shield order, typical damage) are still right after a patch. Those have to be checked against combat logs.

Needs Dalamud, or changes to the plugin:

- Averages, medians and filters in `Managers/Stats`.
- `WebsiteService` (when to send, retry and stop, and the sharing settings).
- `PlayerLinkService` and `StorageService`.
