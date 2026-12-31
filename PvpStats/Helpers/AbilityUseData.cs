using PvpStats.Types.Event.CrystallineConflict;
using PvpStats.Types.Match.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Helpers;

//job abilities that can go to waste, for the Actions tab
internal static class AbilityUseData {
    public const uint PaeanAction = 29400;
    public const uint RadiantAegisAction = 29670;

    //WastedOn is null if the match has no record of the statuses
    public readonly record struct Uses(int Total, Dictionary<string, int>? WastedOn) {
        public int? Wasted => WastedOn?.Values.Sum();
    }

    //both last 10s, and show up at most 1s after the action
    private const float LandSeconds = 1.5f;
    private const float PaeanSeconds = 10f + LandSeconds;
    //a barrier gone with more than this left was used up
    private const float ExpirySeconds = 0.75f;

    public static Uses Count(uint actionId, string player, IEnumerable<KeyActionEvent> keyActions, ReplayRecording? replay, DateTime? matchEnd) {
        var uses = keyActions.Where(x => x.ActionId == actionId && x.Actor == player).OrderBy(x => x.Timestamp).ToList();
        //Radiant Aegis was added later than the rest
        bool known = replay?.Statuses != null && (actionId != RadiantAegisAction || replay.Statuses.Any(x => x.Id == ReplayStatusData.RadiantAegis));
        if(!known) return new(uses.Count, null);
        float end = matchEnd is { } ended ? (float)(ended - replay!.Start).TotalSeconds : float.MaxValue;
        Dictionary<string, int> wastedOn = [];
        foreach(var use in uses) {
            float time = (float)(use.Timestamp - replay!.Start).TotalSeconds;
            //no target means they used it on themselves
            string target = use.Targets.FirstOrDefault() ?? player;
            var on = replay.Statuses!.Where(x => x.Player == target && x.Start >= time - 0.3f);
            bool worked = actionId == PaeanAction
                ? on.Any(x => x.Id == ReplayStatusData.WardensGrace && x.Start <= time + PaeanSeconds)
                : on.Any(x => x.Id == ReplayStatusData.RadiantAegis && x.Start <= time + LandSeconds && x.End < x.Until - ExpirySeconds && x.End < end - 0.5f);
            if(!worked) wastedOn[target] = wastedOn.GetValueOrDefault(target) + 1;
        }
        return new(uses.Count, wastedOn);
    }
}
