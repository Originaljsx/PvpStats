using PvpStats.Helpers;
using PvpStats.Types.Action;
using PvpStats.Types.Event;
using PvpStats.Types.Event.CrystallineConflict;
using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using PvpStats.Types.Player;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace PvpStats.Services.Website;

/// <summary>
/// What the Timeline, Graphs and Actions tabs show, as the website takes it:
/// compressed JSON of whole numbers. Times are hundredths of a second since the
/// gates opened, and players are their place in the list they are sent in.
/// Anything else is -1 minus its name ID.
/// </summary>
internal static class WebsiteTimeline {
    private const int Nobody = -1;
    private static readonly TimeSpan LimitBreakDelay = TimeSpan.FromSeconds(8);

    /// <param name="players">In the order they are sent, which is how the timeline refers to them.</param>
    public static byte[]? Create(CrystallineConflictMatch match, CrystallineConflictMatchTimeline? timeline, IReadOnlyList<PlayerAlias> players) {
        if(timeline?.Kills == null || match.MatchStartTime is not { } start || match.MatchEndTime is not { } end
            || match.Flags.HasFlag(CCValidationFlag.InvalidDirector)) return null;
        var places = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for(int i = 0; i < players.Count; i++) places.TryAdd(players[i].FullName, i);
        int Time(DateTime at) => Math.Clamp((int)Math.Round((at - start).TotalSeconds * 100), 0, 200_000);
        int Place(string? alias) => alias != null && places.TryGetValue(alias, out int place) ? place : Nobody;
        int[] Places(IEnumerable<string>? aliases) => (aliases ?? []).Select(Place).Where(x => x >= 0).Distinct().ToArray();
        object? Snapshot(BattleCharaSnapshot? x) => x == null ? null : new object[] {
            x.MaxHP, x.CurrentHP, x.MaxMP, x.CurrentMP, x.ShieldPercents,
            x.Statuses.Where(y => y.StatusId != 0 && !CombatHelper.IsUselessStatus(y.StatusId)).Select(y => new[] { y.StatusId, y.Param }).ToArray(),
        };
        Dictionary<string, object?>? Snapshots(Dictionary<string, BattleCharaSnapshot>? all) =>
            all?.Where(x => Place(x.Key) >= 0).ToDictionary(x => Place(x.Key).ToString(), x => Snapshot(x.Value));
        object Series(IEnumerable<ProgressEvent>? events) {
            var list = (events ?? []).OrderBy(x => x.Timestamp).ToList();
            return new { t = WebsiteDetails.Steps(list.Select(x => Time(x.Timestamp))), v = WebsiteDetails.Steps(list.Select(x => x.Points)) };
        }
        object Team(CrystallineConflictTeamName team) => Series(timeline.TeamProgress?.GetValueOrDefault(team));
        object Checkpoint(CrystallineConflictTeamName team) => Series(timeline.TeamMidProgress?.GetValueOrDefault(team));

        var content = new {
            v = 1,
            end = Time(end),
            //joined in progress, so the beginning is missing
            late = match.DutyStartTime >= start,
            crystal = Series(timeline.CrystalPosition),
            astra = Team(CrystallineConflictTeamName.Astra),
            umbra = Team(CrystallineConflictTeamName.Umbra),
            astraMid = Checkpoint(CrystallineConflictTeamName.Astra),
            umbraMid = Checkpoint(CrystallineConflictTeamName.Umbra),
            special = (timeline.MapEvents ?? []).Where(x => x.Type == CrystallineConflictMatchEvent.SpecialEvent).Select(x => Time(x.Timestamp)).ToArray(),
            kills = timeline.Kills.OrderBy(x => x.Timestamp).Where(x => Place(x.Victim?.FullName) >= 0).Select(x => new {
                t = Time(x.Timestamp),
                v = Place(x.Victim!.FullName),
                k = Place(x.CreditedKiller?.FullName),
                npc = x.KillerNameId,
                mp = x.VictimLastAliveMP,
                //how long ago they last used Guard
                guard = x.VictimLastGuard is { } guard ? (int?)Math.Clamp((x.Timestamp - guard).TotalSeconds * 100, 0, 200_000) : null,
                vs = Snapshot(x.VictimSnapshot),
                ks = Snapshot(x.CreditedKillerSnapshot),
            }).ToArray(),
            limits = LimitBreaks(timeline).Where(x => Place(x.Cast.Actor?.FullName) >= 0).Select(x => new {
                t = Time(x.Cast.Timestamp),
                hit = x.Effect is { } effect ? (int?)Time(effect.Timestamp) : null,
                a = Place(x.Cast.Actor.FullName),
                id = x.Cast.ActionId,
                on = Place(x.Cast.PlayerTargets.FirstOrDefault()?.FullName),
                all = Places(x.Targets.Select(y => y.FullName)),
                cs = Snapshots(x.Cast.Snapshots),
                es = Snapshots(x.Snapshots),
            }).ToArray(),
            //time, kind, value, then who it affected
            arena = (timeline.ArenaEvents ?? []).Where(x => x.Timestamp >= start).OrderBy(x => x.Timestamp)
                .Select(x => (long[])[Time(x.Timestamp), (int)x.Kind, x.Value, .. Places(x.Players).Select(y => (long)y)]).ToArray(),
            //time, kind, action, who, status, then who it landed on
            keys = (timeline.KeyActions ?? []).Where(x => x.Timestamp >= start && Place(x.Actor) >= 0).OrderBy(x => x.Timestamp)
                .Select(x => (long[])[Time(x.Timestamp), (int)x.Kind, x.ActionId, Place(x.Actor), x.StatusId, .. Places(x.Targets).Select(y => (long)y)]).ToArray(),
            actions = Actions(timeline.PlayerTargetedActionAnalytics, x => Place(x), 0)
                .Concat(Actions(timeline.PlayerTargetedStatusAnalytics, x => Place(x), 1))
                .Concat(Actions(timeline.NameIdTargetedActionAnalytics, x => Nobody - (long)x, 0))
                .Concat(Actions(timeline.NameIdTargetedStatusAnalytics, x => Nobody - (long)x, 1)).ToArray(),
            hasActions = timeline.PlayerTargetedActionAnalytics != null,
            //who, how many, HP restored
            kits = timeline.PlayerMedkitAnalytics?.Where(x => Place(x.Key) >= 0).Select(x => new long[] { Place(x.Key), x.Value.Impacts, x.Value.Heal }).ToArray(),
        };
        using var packed = new MemoryStream();
        using(var gzip = new GZipStream(packed, CompressionLevel.SmallestSize)) {
            JsonSerializer.Serialize(gzip, content);
        }
        return packed.ToArray();

        //who used it, whether it is a status, its ID, casts, hits, then what it did to each target
        IEnumerable<object[]> Actions<T>(Dictionary<T, Dictionary<uint, TargetedActionAnalytics>>? all, Func<T, long> source, int status) where T : notnull =>
            (all ?? []).Where(x => source(x.Key) != Nobody).SelectMany(x => x.Value.Select(y => new object[] {
                source(x.Key), status, y.Key, y.Value.Casts, y.Value.Targets,
                y.Value.PlayerAnalytics.Where(z => Place(z.Key) >= 0).Select(z => Numbers(Place(z.Key), z.Value))
                    .Concat(y.Value.NameIdAnalytics.Select(z => Numbers(Nobody - (long)z.Key, z.Value))).ToArray(),
            }));
    }

    private static long[] Numbers(long target, ActionAnalytics x) =>
        [target, x.Impacts, x.StatusHits, x.StatusMisses, x.Damage, x.ExemptDamage, x.Heal, x.ExemptHeal, x.MPDrain, x.MPGain];

    private record LimitBreakUse(ActionEvent Cast, ActionEvent? Effect, List<PlayerAlias> Targets, Dictionary<string, BattleCharaSnapshot>? Snapshots);

    //each use with what it did, put together as in the match details
    private static IEnumerable<LimitBreakUse> LimitBreaks(CrystallineConflictMatchTimeline timeline) {
        ActionEvent? Effect(ActionEvent cast, uint id) => timeline.LimitBreakEffects?.FirstOrDefault(x => x.ActionId == id
            && x.Actor != null && x.Actor.Equals(cast.Actor) && x.Timestamp >= cast.Timestamp && x.Timestamp - cast.Timestamp <= LimitBreakDelay);
        foreach(var cast in (timeline.LimitBreakCasts ?? []).OrderBy(x => x.Timestamp)) {
            //second hits of the one before
            if((LimitBreak)cast.ActionId is LimitBreak.SkyShatter2 or LimitBreak.TerminalTrigger2 or LimitBreak.Mesotes2) continue;
            var effect = Effect(cast, cast.ActionId);
            List<PlayerAlias> targets = [.. effect?.PlayerTargets ?? []];
            var snapshots = effect?.Snapshots == null ? null : new Dictionary<string, BattleCharaSnapshot>(effect.Snapshots);
            if(effect != null && cast.ActionId == (uint)LimitBreak.SkyShatter && Effect(cast, (uint)LimitBreak.SkyShatter2) is { } second) {
                targets.AddRange(second.PlayerTargets);
                foreach(var snapshot in second.Snapshots ?? []) snapshots?.TryAdd(snapshot.Key, snapshot.Value);
            }
            yield return new(cast, effect, targets, snapshots);
        }
    }
}
