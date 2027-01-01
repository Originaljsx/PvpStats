using LiteDB;
using PvpStats.Helpers;
using PvpStats.Types.Action;
using PvpStats.Types.Display.Action;
using PvpStats.Types.Event;
using PvpStats.Types.Event.CrystallineConflict;
using PvpStats.Types.Player;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Types.Match.Timeline;
internal class CrystallineConflictMatchTimeline : PvpMatchTimeline {
    [BsonIgnore]
    public static uint ActionIdOffset => 0;
    [BsonIgnore]
    public static uint StatusIdOffset => 1000000;
    [BsonIgnore]
    public static uint ActionSetOffset => 2000000;
    [BsonIgnore]
    public static uint UnknownId => 3000000;
    [BsonIgnore]
    public static uint MedkitId => 3000001;

    public List<GenericMatchEvent>? MapEvents { get; set; }
    public List<ArenaEvent>? ArenaEvents { get; set; }
    public List<ProgressEvent>? CrystalPosition { get; set; }
    public Dictionary<CrystallineConflictTeamName, List<ProgressEvent>>? TeamProgress { get; set; }
    public Dictionary<CrystallineConflictTeamName, List<ProgressEvent>>? TeamMidProgress { get; set; }
    public List<KnockoutEvent>? Kills { get; set; }
    public List<ActionEvent>? LimitBreakCasts { get; set; }
    public List<ActionEvent>? LimitBreakEffects { get; set; }
    //defensive cooldowns and crowd control
    public List<KeyActionEvent>? KeyActions { get; set; }

    //public Dictionary<string, Dictionary<uint, uint>>? TotalizedCasts { get; set; }
    //public Dictionary<string, uint>? TotalizedMedkits { get; set; }
    //public Dictionary<string, Dictionary<uint, ActionAnalytics>>? PlayerActionAnalytics { get; set; }

    //actor -> action id
    public Dictionary<string, Dictionary<uint, TargetedActionAnalytics>>? PlayerTargetedActionAnalytics { get; set; }
    public Dictionary<uint, Dictionary<uint, TargetedActionAnalytics>>? NameIdTargetedActionAnalytics { get; set; }
    public Dictionary<string, Dictionary<uint, TargetedActionAnalytics>>? PlayerTargetedStatusAnalytics { get; set; }
    public Dictionary<uint, Dictionary<uint, TargetedActionAnalytics>>? NameIdTargetedStatusAnalytics { get; set; }
    public Dictionary<string, ActionAnalytics>? PlayerMedkitAnalytics { get; set; }
    //player -> barriers given and absorbed
    public Dictionary<string, ShieldAnalytics>? PlayerShieldAnalytics { get; set; }
    public ReplayRecording? Replay { get; set; }
    //player -> damage their mitigation prevented
    public Dictionary<string, MitigationAnalytics>? PlayerMitigationAnalytics { get; set; }
    //player -> extra damage their amplifications added to other players' hits
    public Dictionary<string, AmplificationAnalytics>? PlayerAmplificationAnalytics { get; set; }
    //player -> where their HP restored came from
    public Dictionary<string, HealingAnalytics>? PlayerHealingAnalytics { get; set; }

    public CrystallineConflictMatchTimeline() : base() {

    }

    //after a disconnect the game can send results with only some of the players, so the missing ones didn't leave
    //progress is back at 0 then, or nothing was recorded at all. ccstats-web has the same check
    public bool MissedTheEnd() {
        List<ProgressEvent>?[] teams = [TeamProgress?.GetValueOrDefault(CrystallineConflictTeamName.Astra), TeamProgress?.GetValueOrDefault(CrystallineConflictTeamName.Umbra)];
        return teams.Append(CrystalPosition).All(x => x is not { Count: > 1 })
            || teams.Any(x => x is { Count: > 1 } && x.MaxBy(y => y.Timestamp)!.Points == 0 && x.Any(y => y.Points > 0));
    }

    //with reflected damage from older matches, which only saved it as the attacker hitting themselves
    //left out where two enemies could have reflected it. ccstats-web does the same
    public Dictionary<string, Dictionary<uint, TargetedActionAnalytics>> StatusAnalyticsWithReflects(CrystallineConflictMatch match) {
        var all = (PlayerTargetedStatusAnalytics ?? []).ToDictionary(x => x.Key, x => new Dictionary<uint, TargetedActionAnalytics>(x.Value));
        foreach(var attacker in PlayerTargetedActionAnalytics ?? []) {
            long damage = attacker.Value.Sum(x => x.Value.PlayerAnalytics.GetValueOrDefault(attacker.Key)?.Damage ?? 0)
                - all.Values.SelectMany(x => x).Where(x => ReflectData.Statuses.Values.Contains(x.Key)).Sum(x => x.Value.PlayerAnalytics.GetValueOrDefault(attacker.Key)?.Damage ?? 0);
            var team = match.Players.FirstOrDefault(x => x.Alias.FullName == attacker.Key)?.Team;
            if(damage <= 0 || team == null) continue;
            var foes = match.Players.Where(x => x.Team != null && x.Team != team && x.Job is { } job && ReflectData.Statuses.ContainsKey(job)).ToList();
            if(foes.Count != 1) continue;
            uint status = ReflectData.Statuses[foes[0].Job!.Value];
            all.TryAdd(foes[0].Alias.FullName, []);
            var statuses = all[foes[0].Alias.FullName];
            statuses[status] = statuses.GetValueOrDefault(status, new()) + new TargetedActionAnalytics() { PlayerAnalytics = { [attacker.Key] = new() { Damage = damage } } };
        }
        return all;
    }

    public Dictionary<string, Dictionary<uint, FlattenedActionAnalytics>>? SummarizePlayerAnalytics(CrystallineConflictMatch match) {
        var scoreboard = match.GetPlayerScoreboards();
        Dictionary<string, Dictionary<uint, FlattenedActionAnalytics>>? total = new();
        Dictionary<string, Dictionary<uint, TargetedActionAnalytics>>? targeted = new();

        //add actions
        foreach(var x in PlayerTargetedActionAnalytics ?? []) {
            Dictionary<uint, FlattenedActionAnalytics> actionAnalytics = new();
            total.Add(x.Key, actionAnalytics);
            foreach(var y in x.Value) {
                actionAnalytics.Add(y.Key + ActionIdOffset, y.Value.Summarize());
                //remove reflect damage
                foreach(var z in y.Value.PlayerAnalytics) {
                    if(x.Key == z.Key) {
                        actionAnalytics[y.Key].Damage -= z.Value.Damage;
                    }
                }
            }

            ////add unknown sources
            //if(scoreboard?.TryGetValue((PlayerAlias)x.Key, out var playerScoreboard) ?? false) {
            //    var unknowns = new FlattenedActionAnalytics(playerScoreboard);
            //    foreach(var action in actionAnalytics) {
            //        unknowns.Damage -= action.Value.Damage - action.Value.ExemptDamage;
            //        unknowns.Heal -= action.Value.Heal - action.Value.ExemptHeal;
            //    }
            //    actionAnalytics.Add(UnknownId, unknowns);
            //}
        }

        //add statuses
        foreach(var x in StatusAnalyticsWithReflects(match)) {
            Dictionary<uint, FlattenedActionAnalytics>? actionAnalytics;
            if(!total.TryGetValue(x.Key, out actionAnalytics)) {
                actionAnalytics = new();
                total.Add(x.Key, actionAnalytics);
            }
            foreach(var y in x.Value) {
                actionAnalytics.Add(y.Key + StatusIdOffset, y.Value.Summarize());
            }
        }

        foreach(var x in total) {
            //add unknown source
            Dictionary<uint, FlattenedActionAnalytics> actionAnalytics = x.Value;
            if(scoreboard?.TryGetValue((PlayerAlias)x.Key, out var playerScoreboard) ?? false) {
                var unknowns = new FlattenedActionAnalytics(playerScoreboard);
                foreach(var action in actionAnalytics) {
                    unknowns.Damage -= action.Value.Damage - action.Value.ExemptDamage;
                    unknowns.Heal -= action.Value.Heal - action.Value.ExemptHeal;
                }
                actionAnalytics.Add(UnknownId, unknowns);
            }
        }

        //add medkits
        foreach(var x in PlayerMedkitAnalytics ?? []) {
            Dictionary<uint, FlattenedActionAnalytics>? actionAnalytics;
            if(!total.TryGetValue(x.Key, out actionAnalytics)) {
                actionAnalytics = new();
                total.Add(x.Key, actionAnalytics);
            }
            actionAnalytics.Add(MedkitId, new FlattenedActionAnalytics(x.Value));
        }

        return total;
    }

    public static Dictionary<string, Dictionary<uint, FlattenedActionAnalytics>>? CreateActionSets(Dictionary<string, Dictionary<uint, FlattenedActionAnalytics>> summarized) {
        Dictionary<string, Dictionary<uint, FlattenedActionAnalytics>> results = [];
        Dictionary<uint, uint> actionIdLookup = [];

        //create lookup for id -> action set
        for(int i = 0; i < ActionSet.Sets.Count; i++) {
            var actionSet = ActionSet.Sets[i];
            foreach(var action in actionSet.Actions) {
                actionIdLookup.Add(action.Key, (uint)(i + ActionSetOffset));
            }
        }

        foreach(var player in summarized) {
            Dictionary<uint, FlattenedActionAnalytics> resultAnalytics = [];
            results.Add(player.Key, resultAnalytics);
            foreach(var actionAnalytics in player.Value) {
                if(actionIdLookup.TryGetValue(actionAnalytics.Key, out var setId)) {
                    var setIndex = setId - ActionSetOffset;
                    var actionParams = ActionSet.Sets[(int)setIndex].Actions[actionAnalytics.Key];
                    var transformedAnalytics = actionParams.Transform(actionAnalytics.Value);

                    if(!resultAnalytics.TryGetValue(setId, out var existingSet)) {
                        existingSet = new();
                        resultAnalytics.Add(setId, existingSet);
                    }
                    existingSet += transformedAnalytics;
                    if(!actionParams.IncludeCasts) {
                        existingSet.Casts -= transformedAnalytics.Casts;
                    }
                    if(!actionParams.IncludeTargets) {
                        existingSet.Targets -= transformedAnalytics.Targets;
                    }
                    resultAnalytics[setId] = existingSet;
                } else {
                    resultAnalytics[actionAnalytics.Key] = actionAnalytics.Value;
                }
            }
        }
        return results;
    }

    public Dictionary<string, Dictionary<uint, TargetedActionAnalytics>>? CreatePlayerTargetedActionSets(CrystallineConflictMatch? match = null) {
        Dictionary<string, Dictionary<uint, TargetedActionAnalytics>> results = [];
        Dictionary<uint, uint> actionIdLookup = [];

        //create lookup for id -> action set
        for(int i = 0; i < ActionSet.Sets.Count; i++) {
            var actionSet = ActionSet.Sets[i];
            foreach(var action in actionSet.Actions) {
                actionIdLookup.Add(action.Key, (uint)(i + ActionSetOffset));
            }
        }

        var processTargetedAnalytics = async (Dictionary<string, Dictionary<uint, TargetedActionAnalytics>> playerTargetedAnalytics, uint offset) => {
            foreach(var player in playerTargetedAnalytics) {
                //Dictionary<uint, TargetedActionAnalytics> resultAnalytics = [];
                if(!results.TryGetValue(player.Key, out var resultAnalytics)) {
                    resultAnalytics = new();
                    results.Add(player.Key, resultAnalytics);
                }

                foreach(var actionAnalytics in player.Value) {
                    if(actionIdLookup.TryGetValue(actionAnalytics.Key + offset, out var setId)) {
                        var setIndex = setId - ActionSetOffset;
                        var actionParams = ActionSet.Sets[(int)setIndex].Actions[actionAnalytics.Key + offset];

                        if(!resultAnalytics.TryGetValue(setId, out var existingSet)) {
                            existingSet = new();
                            resultAnalytics.Add(setId, existingSet);
                        }
                        existingSet += actionAnalytics.Value.WithHits(offset == 0 ? player.Key : null, null, actionParams.IncludeTargets);
                        if(!actionParams.IncludeCasts) {
                            existingSet.Casts -= actionAnalytics.Value.Casts;
                        }
                        if(!actionParams.IncludeTargets) {
                            existingSet.Targets -= actionAnalytics.Value.Targets;
                        }
                        resultAnalytics[setId] = existingSet;
                    }
                    //add original
                    resultAnalytics[actionAnalytics.Key + offset] = actionAnalytics.Value.WithHits(offset == 0 ? player.Key : null, null);
                }
            }
        };
        processTargetedAnalytics(PlayerTargetedActionAnalytics ?? [], 0);
        processTargetedAnalytics(match != null ? StatusAnalyticsWithReflects(match) : PlayerTargetedStatusAnalytics ?? [], StatusIdOffset);
        return results;
    }

    public Dictionary<uint, Dictionary<uint, TargetedActionAnalytics>>? CreateNameIdTargetedActionSets() {
        Dictionary<uint, Dictionary<uint, TargetedActionAnalytics>> results = [];
        Dictionary<uint, uint> actionIdLookup = [];

        //create lookup for id -> action set
        for(int i = 0; i < ActionSet.Sets.Count; i++) {
            var actionSet = ActionSet.Sets[i];
            foreach(var action in actionSet.Actions) {
                actionIdLookup.Add(action.Key, (uint)(i + ActionSetOffset));
            }
        }

        var processTargetedAnalytics = async (Dictionary<uint, Dictionary<uint, TargetedActionAnalytics>> playerTargetedAnalytics, uint offset) => {
            foreach(var nameId in playerTargetedAnalytics) {
                if(!results.TryGetValue(nameId.Key, out var resultAnalytics)) {
                    resultAnalytics = new();
                    results.Add(nameId.Key, resultAnalytics);
                }

                foreach(var actionAnalytics in nameId.Value) {
                    if(actionIdLookup.TryGetValue(actionAnalytics.Key + offset, out var setId)) {
                        var setIndex = setId - ActionSetOffset;
                        var actionParams = ActionSet.Sets[(int)setIndex].Actions[actionAnalytics.Key + offset];

                        if(!resultAnalytics.TryGetValue(setId, out var existingSet)) {
                            existingSet = new();
                            resultAnalytics.Add(setId, existingSet);
                        }
                        existingSet += actionAnalytics.Value.WithHits(null, offset == 0 ? nameId.Key : null, actionParams.IncludeTargets);
                        if(!actionParams.IncludeCasts) {
                            existingSet.Casts -= actionAnalytics.Value.Casts;
                        }
                        if(!actionParams.IncludeTargets) {
                            existingSet.Targets -= actionAnalytics.Value.Targets;
                        }
                        resultAnalytics[setId] = existingSet;
                    }
                    //add original
                    resultAnalytics[actionAnalytics.Key + offset] = actionAnalytics.Value.WithHits(null, offset == 0 ? nameId.Key : null);
                }
            }
        };
        processTargetedAnalytics(NameIdTargetedActionAnalytics ?? [], 0);
        processTargetedAnalytics(NameIdTargetedStatusAnalytics ?? [], StatusIdOffset);
        return results;
    }

    public Dictionary<uint, Dictionary<uint, FlattenedActionAnalytics>>? SummarizeNameIdAnalytics(CrystallineConflictMatch match) {
        Dictionary<uint, Dictionary<uint, FlattenedActionAnalytics>>? results = new();
        //add actions
        foreach(var x in NameIdTargetedActionAnalytics ?? []) {
            Dictionary<uint, FlattenedActionAnalytics> actionAnalytics = new();
            results.Add(x.Key, actionAnalytics);
            foreach(var y in x.Value) {
                actionAnalytics.Add(y.Key + ActionIdOffset, y.Value.Summarize());
            }
        }
        //add statuses
        foreach(var x in NameIdTargetedStatusAnalytics ?? []) {
            Dictionary<uint, FlattenedActionAnalytics> actionAnalytics = new();
            results.Add(x.Key, actionAnalytics);
            foreach(var y in x.Value) {
                actionAnalytics.Add(y.Key + StatusIdOffset, y.Value.Summarize());
            }
        }
        return results;
    }
}
