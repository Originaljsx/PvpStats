# Tests

`dotnet test PvpStats.Tests` runs them. They need the .NET 10 SDK, but neither the game nor Dalamud: the
project compiles the plugin's own files that don't use either (see `PvpStats.Tests.csproj`). The GitHub workflow
runs them before it builds or releases anything.

A skipped test is a known bug. It says what should happen; remove its `Skip` when the bug is fixed.

## What they cover

- `Stats`: shields, who hit a shield, mitigation, amplification, healing, scoreboard columns and contributions, the Actions tab's
  sums, ranks, and how replays, limit gauges and medicine kits are stored.
- `Website`: which matches are shared, the scoreboard, Advanced columns, replay and timeline as they are sent, and the calls to the website.

## What they can't cover

Needs the game running:

- Reading a match: the hooks and packets in `MatchManager` and the three managers based on it, `MemoryService`, `AtkNodeService`,
  `GameStateService`, and the structs in `Types/ClientStruct`. A game patch can break these without a test noticing.
- What feeds the calculations: which hits, statuses and heals the Crystalline Conflict manager passes on, whose they are, and splitting healing ticks.
- `ReplayRecorder` and `LimitGaugeReader`, which watch characters and the game's windows.
- Every window and list.
- Whether the numbers in the data files (reductions, shield order, usual damage) are still right after a patch. That takes combat logs.

Needs Dalamud's libraries or a change to the plugin, but not the game:

- Totals over many matches: the averages, medians and filters in `Managers/Stats`.
- `WebsiteService`, which decides when to send, retry and stop, and what the sharing settings leave out.
- `PlayerLinkService` and `StorageService`.
