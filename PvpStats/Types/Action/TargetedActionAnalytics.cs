using PvpStats.Types.Display.Action;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Types.Action;
internal class TargetedActionAnalytics {

    public int Casts { get; set; }
    public int Targets { get; set; }
    public Dictionary<string, ActionAnalytics> PlayerAnalytics { get; set; } = [];
    public Dictionary<uint, ActionAnalytics> NameIdAnalytics { get; set; } = [];

    public static TargetedActionAnalytics operator +(TargetedActionAnalytics a, TargetedActionAnalytics b) {
        var result = new TargetedActionAnalytics();
        result.Casts = a.Casts + b.Casts;
        result.Targets = a.Targets + b.Targets;
        //result.HostileTargets = a.HostileTargets + b.HostileTargets;
        //result.UnknownTargets = a.UnknownTargets + b.UnknownTargets;
        MergeDictionaries(result.PlayerAnalytics, a.PlayerAnalytics);
        MergeDictionaries(result.PlayerAnalytics, b.PlayerAnalytics);
        MergeDictionaries(result.NameIdAnalytics, a.NameIdAnalytics);
        MergeDictionaries(result.NameIdAnalytics, b.NameIdAnalytics);
        return result;
    }

    private static void MergeDictionaries<TKey>(
        Dictionary<TKey, ActionAnalytics> target,
        Dictionary<TKey, ActionAnalytics> source
    ) where TKey : notnull {
        foreach(var kvp in source) {
            if(target.TryGetValue(kvp.Key, out var existing)) {
                target[kvp.Key] = existing + kvp.Value;
            } else {
                target[kvp.Key] = kvp.Value;
            }
        }
    }

    //effects on the caster (combos, lifesteal, reflected damage) add an impact on them for every packet, up to two per cast.
    //the caster's real hits are what the other targets leave of the total. null for statuses, which don't have these effects
    public TargetedActionAnalytics WithHits(string? player, uint? nameId, bool countHits = true) {
        int others = PlayerAnalytics.Where(x => x.Key != player).Sum(x => x.Value.Impacts) + NameIdAnalytics.Where(x => x.Key != nameId).Sum(x => x.Value.Impacts);
        ActionAnalytics count(ActionAnalytics x, bool isCaster) {
            int hits = isCaster ? Math.Min(x.Impacts, Math.Max(0, Targets - others)) : x.Impacts;
            var result = new ActionAnalytics() + x;
            result.Hits = countHits ? hits : 0;
            result.Impacts = hits > 0 ? hits : Casts;
            return result;
        }
        return new() {
            Casts = Casts,
            Targets = Targets,
            PlayerAnalytics = PlayerAnalytics.ToDictionary(x => x.Key, x => count(x.Value, x.Key == player)),
            NameIdAnalytics = NameIdAnalytics.ToDictionary(x => x.Key, x => count(x.Value, x.Key == nameId)),
        };
    }

    public FlattenedActionAnalytics Summarize() {
        FlattenedActionAnalytics a = new();
        foreach(var analytics in PlayerAnalytics) {
            a += analytics.Value;
        }
        foreach(var analytics in NameIdAnalytics) {
            a += analytics.Value;
        }
        a.Casts = Casts;
        a.Targets = Targets;
        return a;
    }
}
