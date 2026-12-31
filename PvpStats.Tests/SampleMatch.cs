using PvpStats.Types.Match;
using PvpStats.Types.Player;
using System;
using System.Linq;

namespace PvpStats.Tests;

//ranked match, players 0-4 are Astra (won), 5-9 Umbra. local player is 0
internal static class SampleMatch {
    public static readonly DateTime Start = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime End = Start.AddSeconds(240);
    private static readonly string[] Letters = ["Alfa", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel", "India", "Juliett"];
    private static readonly Job[] Jobs = [Job.PLD, Job.WHM, Job.DRG, Job.BRD, Job.BLM, Job.WAR, Job.SGE, Job.NIN, Job.MCH, Job.PCT];

    public static PlayerAlias Alias(int i) => new($"Test {Letters[i]}", "Siren");
    public static string Name(int i) => Alias(i).FullName;

    public static CrystallineConflictMatch Create() {
        CrystallineConflictMatch match = new() {
            DutyStartTime = Start.AddSeconds(-60),
            MatchStartTime = Start,
            MatchEndTime = End,
            IsCompleted = true,
            MatchType = CrystallineConflictMatchType.Ranked,
            Arena = CrystallineConflictMap.CloudNine,
            LocalPlayer = Alias(0),
            DataCenter = "Aether",
            GameVersion = "2026.11.10.0000.0000",
            PluginVersion = "2.8.0.38",
            MatchWinner = CrystallineConflictTeamName.Astra,
            PostMatch = new() {
                MatchWinner = CrystallineConflictTeamName.Astra,
                MatchDuration = TimeSpan.FromSeconds(239.6),
                RankBefore = new() { Tier = ArenaTier.Diamond, Riser = 1, Stars = 2, Credit = 0 },
                RankAfter = new() { Tier = ArenaTier.Crystal, Credit = 1_234 },
            },
        };
        foreach(var (team, first) in new[] { (CrystallineConflictTeamName.Astra, 0), (CrystallineConflictTeamName.Umbra, 5) }) {
            var places = Enumerable.Range(first, 5).ToList();
            match.Teams[team] = new() {
                TeamName = team,
                Players = [.. places.Select(i => new CrystallineConflictPlayer(Alias(i), Jobs[i], new(ArenaTier.Diamond, 2)) { Team = team, AccountId = 987_654_321, ContentId = 123_456_789 })],
            };
            var rows = places.Select(i => new CrystallineConflictPostMatchRow {
                Player = Alias(i), Team = team, Job = Jobs[i], PlayerRank = new(ArenaTier.Diamond, 2),
                Kills = i % 5, Deaths = 1, Assists = 5, DamageDealt = 500_000 + i, DamageTaken = 400_000 + i, HPRestored = 300_000 + i,
                TimeOnCrystal = TimeSpan.FromSeconds(10.4 + i),
            }).ToList();
            match.PostMatch.Teams[team] = new() {
                TeamName = team, Progress = first == 0 ? 100 : 43.7f, PlayerStats = rows,
                TeamStats = new() {
                    Team = team, Kills = rows.Sum(x => x.Kills), Deaths = rows.Sum(x => x.Deaths), Assists = rows.Sum(x => x.Assists),
                    DamageDealt = rows.Sum(x => x.DamageDealt), DamageTaken = rows.Sum(x => x.DamageTaken), HPRestored = rows.Sum(x => x.HPRestored),
                    TimeOnCrystal = TimeSpan.FromTicks(rows.Sum(x => x.TimeOnCrystal.Ticks)),
                },
            };
        }
        return match;
    }
}
