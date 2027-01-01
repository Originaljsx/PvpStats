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
    //from use to being up again, for Guard and Guardian
    public const float Cooldown = 30f;
    //cast time of Standard-issue Elixir
    public const float ElixirSeconds = 4.5f;

    //in the order they're shown
    //Seconds: full duration of the ones that only start counting down after their animation
    public static readonly (uint Id, float? Seconds)[] Statuses = [
        (1302, 10f), //Hallowed Ground
        (3039, 10f), //Undead Redemption
        (1240, 4f), //Chiten
        (4096, null), //Hardened Scales, from Snake Scales
        (3119, null), //Mesotes, on the sage's party inside
        (3120, null), //Lype, on enemies inside. they can damage players with Mesotes
        (1301, null), //Covered, from Guardian. On the ally, the paladin has 1300
        (Paean, null),
        (WardensGrace, null),
        (3248, null), //Resilience, from Purify
        (3191, null), //Death Link, from Seiton Tenchu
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

    //raise the damage a player takes, in the order they're shown. off by default
    public static readonly uint[] Vulnerability = [
        3085, //Miracle of Nature
        3154, //Chain Saw
        3053, //Relentless Shrapnel
        4283, //Shield Smite
        3029, //Onslaught
        1406, //Chain Stratagem
        1451, //Lord of Crowns
        3113, //Toxikon
        4303, //Dokumori
        4111, //Clawed Muse
        3202, //Kuzushi
        4306, //Debana
        3242, //Monomachy
        4099, //Noxious Gnash
        3177, //Life of the Dragon
    ];
    //the same, with the ones that raise the damage a player deals
    public static readonly uint[] Amplification = [
        ..Vulnerability,
        3105, //Celestial River
        3145, //Heroes' Fantasia
        3139, //Frontline March
        4119, //Star Prism
        3093, //Desperate Measures
        2282, //Embolden
        2022, //Saber Dance
        1991, //Sword Oath
        3042, //No Mercy
        4109, //Pom Muse
    ];
    public const uint MiracleOfNature = 3085;
    public const uint CelestialRiver = 3105;
    //it loses a stack this often, and the game sends the full 15s again each time
    private const float CelestialRiverSeconds = 5f;
    //there's an icon for each number of stacks
    public static readonly IReadOnlyDictionary<uint, int> MaxStacks = new Dictionary<uint, int> {
        { 3053, 5 }, //Relentless Shrapnel
        { CelestialRiver, 3 },
    };

    internal static float SecondsLeft(ReplayStatus status, float time) {
        float until = status.Id == CelestialRiver ? Math.Min(status.Until, status.Start + CelestialRiverSeconds * Math.Max(1, status.Stacks)) : status.Until;
        return until - time;
    }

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

    //when each Guard or Guardian was used and when it was up again. a knockout resets both, seen in recorded matches
    internal static List<(float Start, float End)> Cooldowns(IEnumerable<float> starts, List<ReplayCodec.PlayerSample> samples) {
        List<(float Start, float End)> cooldowns = [];
        foreach(float start in starts.Order()) {
            //pressing Guard again to end it is also in the timeline. the second is for imprecise times
            if(cooldowns.Count > 0 && start < cooldowns[^1].End - 1f) continue;
            int knockout = samples.FindIndex(x => x.Time > start && x.Hp == 0);
            float end = start + Cooldown;
            cooldowns.Add((start, knockout < 0 ? end : Math.Min(end, samples[knockout].Time)));
        }
        return cooldowns;
    }
}
