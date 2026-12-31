using PvpStats.Types.Match.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Helpers;

//statuses shown as icons over players in the replay. Guard is recorded separately
public static class ReplayStatusData {
    public const uint Paean = 3143;
    //the Warden's Paean turns into this when it removes or blocks something
    public const uint WardensGrace = 2178;
    //recorded for the Actions tab, has no icon
    public const uint RadiantAegis = 3224;

    public const float GuardSeconds = 4f;
    //from use to being up again
    public const float GuardCooldown = 30f;
    //cast time of Standard-issue Elixir
    public const float ElixirSeconds = 4.5f;

    //in the order they're shown
    //Seconds: full duration of the ones that only start counting down after their animation
    public static readonly (uint Id, float? Seconds)[] Statuses = [
        (1302, 10f), //Hallowed Ground
        (3039, 10f), //Undead Redemption
        (1240, 4f), //Chiten
        (3119, null), //Mesotes, on the sage's party inside
        (3120, null), //Lype, on enemies inside. they can damage players with Mesotes
        (1301, null), //Covered, from Guardian. On the ally, the paladin has 1300
        (Paean, null),
        (WardensGrace, null),
        (3248, null), //Resilience, from Purify
        (1343, null), //Stun
        (1347, null), //Silence
        (3219, null), //Deep Freeze
        (3085, null), //Miracle of Nature
        (3023, null), //Hysteria
        (3024, null), //Seduced
        (3174, null), //Meteodrive
        (1345, null), //Bind
        (1344, null), //Heavy
    ];

    //from the green orbs on Cloud Nine and the bomb orbs on Volcanic Heart
    public const uint SwiftSprint = 4385;
    public const uint Hardcore = 2994;
    public const int HardcoreStacks = 10;

    //each orb starts it over with one more stack
    internal static int StacksAt(List<ReplayStatus> statuses, uint id, float time) {
        var seen = statuses.Where(x => x.Id == id && x.Start <= time).OrderByDescending(x => x.Start).ToList();
        int stacks = Math.Min(1, seen.Count);
        while(stacks > 0 && stacks < seen.Count && stacks < HardcoreStacks && seen[stacks].End > seen[stacks - 1].Start - 0.7f) stacks++;
        return stacks;
    }

    //when each Guard was used and when it was up again. a knockout resets it, seen in the logs
    internal static List<(float Start, float End)> GuardCooldowns(IEnumerable<float> starts, List<ReplayCodec.PlayerSample> samples) {
        List<(float Start, float End)> cooldowns = [];
        foreach(float start in starts.Order()) {
            //pressing it again to end it is also in the timeline. the second is for imprecise times
            if(cooldowns.Count > 0 && start < cooldowns[^1].End - 1f) continue;
            int knockout = samples.FindIndex(x => x.Time > start && x.Hp == 0);
            float end = start + GuardCooldown;
            cooldowns.Add((start, knockout < 0 ? end : Math.Min(end, samples[knockout].Time)));
        }
        return cooldowns;
    }
}
