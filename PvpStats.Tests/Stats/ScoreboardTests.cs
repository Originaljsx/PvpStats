using PvpStats.Types.Action;
using PvpStats.Types.Display;
using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using PvpStats.Types.Player;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PvpStats.Tests.Stats;

public class ScoreboardTests {
    private static CCScoreboardTally Tally(long kills, long deaths, long assists, long damage, double crystal = 0) => new() {
        Kills = kills, Deaths = deaths, Assists = assists, DamageDealt = damage, DamageTaken = damage / 2, HPRestored = damage / 4,
        TimeOnCrystal = TimeSpan.FromSeconds(crystal), TimeOnCrystalTicks = TimeSpan.FromSeconds(crystal).Ticks,
    };

    [Fact]
    public void Works_out_the_per_life_and_per_kill_columns() {
        var tally = Tally(3, 1, 5, 800_000);
        tally.TeamKills = 10;
        Assert.Equal(8, tally.KillsAndAssists);
        Assert.Equal(100_000, tally.DamageDealtPerKA);
        Assert.Equal(400_000, tally.DamageDealtPerLife);
        Assert.Equal(200_000, tally.DamageTakenPerLife);
        Assert.Equal(100_000, tally.HPRestoredPerLife);
        Assert.Equal(8, tally.KDA);
        Assert.Equal(0.8, tally.KillParticipationRate, 6);
    }

    [Fact]
    public void Does_not_divide_by_no_kills_or_no_deaths() {
        var tally = Tally(0, 0, 0, 500_000);
        Assert.Equal(500_000, tally.DamageDealtPerKA);
        Assert.Equal(500_000, tally.DamageDealtPerLife);
        Assert.Equal(0, tally.KDA);
    }

    [Fact]
    public void Removing_a_match_undoes_adding_it() {
        var total = Tally(3, 1, 5, 800_000, 30);
        var match = Tally(2, 4, 6, 300_000, 45);
        total.AddScoreboard(match);
        Assert.Equal((5, 5, 11, 1_100_000), (total.Kills, total.Deaths, total.Assists, total.DamageDealt));
        Assert.Equal(TimeSpan.FromSeconds(75).Ticks, total.TimeOnCrystalTicks);
        Assert.Equal(2, total.Size);
        total.RemoveScoreboard(match);
        Assert.Equal((3, 1, 5, 800_000), (total.Kills, total.Deaths, total.Assists, total.DamageDealt));
        Assert.Equal(TimeSpan.FromSeconds(30).Ticks, total.TimeOnCrystalTicks);
        Assert.Equal(1, total.Size);
    }

    [Fact]
    public void A_contribution_is_the_share_of_the_team() {
        CCScoreboardDouble share = new(Tally(1, 0, 3, 200_000, 30), Tally(4, 0, 12, 800_000, 120));
        Assert.Equal(0.25, share.Kills);
        Assert.Equal(0, share.Deaths);
        Assert.Equal(0.25, share.DamageDealt);
        Assert.Equal(0.25, share.KillsAndAssists);
        Assert.Equal(0.25, share.TimeOnCrystal);
    }

    [Fact]
    public void Averages_every_column() {
        var average = (CCScoreboardDouble)Tally(4, 2, 6, 800_000, 60) / 2;
        Assert.Equal((2, 1, 3, 400_000, 5, 30), (average.Kills, average.Deaths, average.Assists, average.DamageDealt, average.KillsAndAssists, average.TimeOnCrystal));
    }

    [Fact]
    public void Knows_who_won() {
        var match = SampleMatch.Create();
        Assert.True(match.IsWin);
        Assert.False(match.IsLoss);
        match.MatchWinner = CrystallineConflictTeamName.Umbra;
        Assert.True(match.IsLoss);
        match.MatchWinner = null;
        Assert.False(match.IsWin || match.IsLoss);
        match.LocalPlayer = new("Only Watching", "Siren");
        Assert.True(match.IsSpectated);
    }

    [Fact]
    public void Contributions_of_a_team_add_up_to_one() {
        var match = SampleMatch.Create();
        var shares = match.GetPlayerContributions()!;
        Assert.Equal(10, shares.Count);
        foreach(var team in match.Teams.Values) {
            Assert.Equal(1, team.Players.Sum(x => shares[x.Alias].DamageDealt), 6);
            Assert.Equal(1, team.Players.Sum(x => shares[x.Alias].TimeOnCrystal), 6);
        }
    }

    [Fact]
    public void The_share_of_no_kills_and_assists_is_zero() {
        Assert.Equal(0, new CCScoreboardDouble(Tally(0, 1, 0, 100), Tally(0, 5, 0, 500)).KillsAndAssists);
    }
}

public class ActionAnalyticsTests {
    private const uint Meteodrive = 29485, MeteodriveStatus = 3175, SkyShatter = 29498, SkyShatter2 = 29499;

    private static TargetedActionAnalytics Used(string target, long damage, int casts = 1, long exempt = 0) => new() {
        Casts = casts, Targets = 1, PlayerAnalytics = { [target] = new() { Impacts = 1, Damage = damage, ExemptDamage = exempt } },
    };

    private static uint SetOf(uint action) =>
        (uint)Types.Display.Action.ActionSet.Sets.FindIndex(x => x.Actions.ContainsKey(action)) + CrystallineConflictMatchTimeline.ActionSetOffset;

    [Fact]
    public void Adding_uses_together_keeps_each_target() {
        var sum = Used("A", 100) + Used("A", 50) + Used("B", 7);
        Assert.Equal((3, 3), (sum.Casts, sum.Targets));
        Assert.Equal((150, 2), (sum.PlayerAnalytics["A"].Damage, sum.PlayerAnalytics["A"].Impacts));
        Assert.Equal(7, sum.PlayerAnalytics["B"].Damage);
        Assert.Equal(157, sum.Summarize().Damage);
    }

    [Fact]
    public void What_no_action_explains_is_unknown_and_exempt_damage_is_not_expected_on_the_scoreboard() {
        var match = SampleMatch.Create();
        string player = SampleMatch.Name(0), enemy = SampleMatch.Name(5);
        long scoreboard = match.GetPlayerScoreboards()![match.LocalPlayer!].DamageDealt;
        CrystallineConflictMatchTimeline timeline = new() {
            PlayerTargetedActionAnalytics = new() { [player] = new() { [SkyShatter] = Used(enemy, 30_000, exempt: 10_000) } },
            PlayerTargetedStatusAnalytics = new() { [player] = new() { [MeteodriveStatus] = Used(enemy, 5_000) } },
        };
        var summary = timeline.SummarizePlayerAnalytics(match)![player];
        Assert.Equal(30_000, summary[SkyShatter].Damage);
        Assert.Equal(5_000, summary[MeteodriveStatus + CrystallineConflictMatchTimeline.StatusIdOffset].Damage);
        Assert.Equal(scoreboard - 25_000, summary[CrystallineConflictMatchTimeline.UnknownId].Damage);
    }

    [Fact]
    public void Damage_reflected_onto_the_attacker_is_not_theirs() {
        string player = SampleMatch.Name(0);
        var use = Used(SampleMatch.Name(5), 1_000) + Used(player, 300);
        CrystallineConflictMatchTimeline timeline = new() { PlayerTargetedActionAnalytics = new() { [player] = new() { [SkyShatter] = use } } };
        Assert.Equal(1_000, timeline.SummarizePlayerAnalytics(SampleMatch.Create())![player][SkyShatter].Damage);
    }

    //an enemy of Umbra's GNB hit them for 1,000 and got 300 back
    private static (CrystallineConflictMatch Match, CrystallineConflictMatchTimeline Timeline) Reflected(params Job[] umbra) {
        var match = SampleMatch.Create();
        for(int i = 0; i < 5; i++) match.Players.First(x => x.Alias.FullName == SampleMatch.Name(5 + i)).Job = umbra.ElementAtOrDefault(i) is var job && i < umbra.Length ? job : Job.WHM;
        var use = Used(SampleMatch.Name(5), 1_000) + Used(SampleMatch.Name(0), 300);
        return (match, new() { PlayerTargetedActionAnalytics = new() { [SampleMatch.Name(0)] = new() { [SkyShatter] = use } } });
    }

    [Fact]
    public void Reflected_damage_of_older_matches_goes_to_the_only_enemy_who_could_reflect_it() {
        const uint nebula = PvpStats.Helpers.ReflectData.Nebula;
        var (match, timeline) = Reflected(Job.GNB);
        string player = SampleMatch.Name(0), enemy = SampleMatch.Name(5);
        long scoreboard = match.GetPlayerScoreboards()![(PlayerAlias)enemy].DamageDealt;
        var summary = timeline.SummarizePlayerAnalytics(match)![enemy];
        Assert.Equal(300, summary[nebula + CrystallineConflictMatchTimeline.StatusIdOffset].Damage);
        Assert.Equal(scoreboard - 300, summary[CrystallineConflictMatchTimeline.UnknownId].Damage);
        Assert.Equal(300, timeline.CreatePlayerTargetedActionSets(match)![enemy][nebula + CrystallineConflictMatchTimeline.StatusIdOffset].PlayerAnalytics[player].Damage);
        //what's saved stays the same
        Assert.Null(timeline.PlayerTargetedStatusAnalytics);
    }

    [Fact]
    public void Reflected_damage_isnt_guessed_or_counted_twice() {
        var (match, timeline) = Reflected(Job.GNB, Job.SAM);
        Assert.Empty(timeline.StatusAnalyticsWithReflects(match));
        (match, timeline) = Reflected(Job.GNB);
        timeline.PlayerTargetedStatusAnalytics = new() { [SampleMatch.Name(5)] = new() { [PvpStats.Helpers.ReflectData.Nebula] = Used(SampleMatch.Name(0), 300) } };
        Assert.Equal(300, timeline.StatusAnalyticsWithReflects(match)[SampleMatch.Name(5)][PvpStats.Helpers.ReflectData.Nebula].Summarize().Damage);
    }

    [Fact]
    public void A_set_adds_its_parts_and_counts_the_cast_once() {
        string player = SampleMatch.Name(0), enemy = SampleMatch.Name(5);
        CrystallineConflictMatchTimeline timeline = new() {
            PlayerTargetedActionAnalytics = new() { [player] = new() { [SkyShatter] = Used(enemy, 20_000), [SkyShatter2] = Used(enemy, 10_000) } },
        };
        var set = CrystallineConflictMatchTimeline.CreateActionSets(timeline.SummarizePlayerAnalytics(SampleMatch.Create())!)![player][SetOf(SkyShatter)];
        Assert.Equal((30_000, 1, 1), (set.Damage, set.Casts, set.Targets));
        var targeted = timeline.CreatePlayerTargetedActionSets()![player][SetOf(SkyShatter)];
        Assert.Equal((30_000, 1, 1), (targeted.PlayerAnalytics[enemy].Damage, targeted.Casts, targeted.Targets));
    }

    [Fact]
    public void The_targets_of_a_set_add_up_to_its_total() {
        string player = SampleMatch.Name(0), enemy = SampleMatch.Name(5);
        CrystallineConflictMatchTimeline timeline = new() {
            PlayerTargetedActionAnalytics = new() { [player] = new() { [Meteodrive] = Used(enemy, 20_000) } },
            PlayerTargetedStatusAnalytics = new() { [player] = new() { [MeteodriveStatus] = Used(enemy, 5_000) } },
        };
        var total = CrystallineConflictMatchTimeline.CreateActionSets(timeline.SummarizePlayerAnalytics(SampleMatch.Create())!)![player][SetOf(Meteodrive)];
        var targeted = timeline.CreatePlayerTargetedActionSets()![player][SetOf(Meteodrive)];
        Assert.Equal(total.Damage, targeted.PlayerAnalytics[enemy].Damage);
    }

    [Fact]
    public void Effects_on_the_caster_are_not_hits() {
        const uint Paean = 29400, HarmonicArrow = 29392;
        const string player = "A", ally = "B", enemy = "C";
        CrystallineConflictMatchTimeline timeline = new() {
            PlayerTargetedActionAnalytics = new() {
                [player] = new() {
                    //15 on an ally, 2 on themselves
                    [Paean] = new() { Casts = 17, Targets = 17, PlayerAnalytics = { [ally] = new() { Impacts = 15 }, [player] = new() { Impacts = 32 } } },
                    //reflected damage, never a target
                    [HarmonicArrow] = new() { Casts = 10, Targets = 14, PlayerAnalytics = { [enemy] = new() { Impacts = 14, Damage = 70_000 }, [player] = new() { Impacts = 20, Damage = 5_000 } } },
                },
            },
        };
        var actions = timeline.CreatePlayerTargetedActionSets()![player];
        Assert.Equal((15, 2), (actions[Paean].PlayerAnalytics[ally].Hits, actions[Paean].PlayerAnalytics[player].Hits));
        var arrow = actions[HarmonicArrow].PlayerAnalytics;
        Assert.Equal((14, 0), (arrow[enemy].Hits, arrow[player].Hits));
        Assert.Equal((5_000f, 500f), (arrow[enemy].AverageDamage, arrow[player].AverageDamage));
        //what's saved stays the same
        Assert.Equal(32, timeline.PlayerTargetedActionAnalytics[player][Paean].PlayerAnalytics[player].Impacts);
    }

    [Fact]
    public void No_action_is_in_two_sets() {
        var actions = Types.Display.Action.ActionSet.Sets.SelectMany(x => x.Actions.Keys).ToList();
        Assert.Equal(actions.Count, actions.Distinct().Count());
    }
}

public class PlayerTests {
    [Fact]
    public void Splits_a_full_name() {
        var alias = (PlayerAlias)"Sarah Montcroix Siren";
        Assert.Equal(("Sarah Montcroix", "Siren", "Sarah", "Montcroix"), (alias.Name, alias.HomeWorld, alias.FirstName, alias.LastName));
        Assert.True(alias.Equals("sarah montcroix siren"));
    }

    [Fact]
    public void Equal_names_have_equal_hashes() {
        PlayerAlias a = new("Sarah Montcroix", "Siren"), b = new("SARAH MONTCROIX", "Siren");
        Assert.True(a == b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Orders_ranks_from_unranked_to_the_most_credit() {
        PlayerRank[] ranks = [
            PlayerRank.MinRank,
            new(ArenaTier.Bronze, 3), new(ArenaTier.Bronze, 1), new(ArenaTier.Gold, 4),
            new() { Tier = ArenaTier.Gold, Riser = 4, Stars = 2 }, new(ArenaTier.Diamond, 1),
            new() { Tier = ArenaTier.Crystal, Credit = 50 }, new() { Tier = ArenaTier.Omega, Credit = 2_000 }, new() { Tier = ArenaTier.Ultima, Credit = 3_000 },
        ];
        for(int i = 1; i < ranks.Length; i++) Assert.True(ranks[i].CompareTo(ranks[i - 1]) > 0, $"{ranks[i]} is not above {ranks[i - 1]}");
    }
}
