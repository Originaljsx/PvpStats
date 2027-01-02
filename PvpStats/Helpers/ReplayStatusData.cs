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

    //from ffxiv.consolegameswiki.com, with the official job guide's numbers where the wiki's are older. the game's own description is used for the rest
    public static readonly IReadOnlyDictionary<uint, string> Tips = new Dictionary<uint, string> {
        { 1302, "Renders you impervious to most attacks." }, //Hallowed Ground
        { 3039, "Most attacks cannot reduce your HP to less than 1, and you absorb 100% of weaponskill damage dealt as HP." }, //Undead Redemption
        { 1240, "Reduces damage taken by 33% and delivers an attack with a potency of 4,000 every time you suffer damage.\nAdditional Effect: Afflicts target with Kuzushi" }, //Chiten
        { 4096, "Reduces damage taken by 50% and grants immunity to Stun, Heavy, Bind, Silence, Half-asleep, Sleep, Deep Freeze, and knockback and draw-in effects.\nUnable to move while under the effect of Hardened Scales." }, //Snake Scales
        { 3119, "Negates all damage from enemies who are not under the effect of Lype." }, //Mesotes
        { 3120, "Damage over time\nPotency: 9,000" }, //Lype
        { 1301, "The paladin takes all damage intended for the targeted party member." }, //Guardian
        { 3143, "Creates a barrier that will nullify the next status affliction that can be removed by Purify.\nGrants Warden's Grace upon successfully removing or nullifying a status affliction." }, //The Warden's Paean
        { 2178, "Reduces damage taken by 25% while increasing HP recovered by healing actions and movement speed by 25%." }, //Warden's Grace
        { 3248, "Nullifies status afflictions that can be removed by Purify, as well as knockback and draw-in effects." }, //Resilience
        { 3191, "Defeating an enemy under the effect of Death Link will grant Unsealed Seiton Tenchu, allowing a second execution of Seiton Tenchu." }, //Death Link
        { 1343, "Unable to execute actions." }, //Stun
        { 1347, "A stifling magic is preventing the use of any actions." }, //Silence
        { 3219, "Frozen solid and unable to execute actions." }, //Deep Freeze
        { 3023, "Afflicted enemies are unable to act of their own free will." }, //Hysteria
        { 3024, "Renders targets unable to act of their own volition.\nDamage dealt by the dancer extends the effect duration by 2s. This effect can only be extended once." }, //Seduced
        { 3174, "Renders target unable to move." }, //Meteodrive
        { 1345, "Unable to move." }, //Bind
        { 1344, "Movement speed is reduced." }, //Heavy
        { 3154, "Increases target's damage taken by 20%." }, //Chain Saw
        { 3053, "Increases target's damage taken by 5%." }, //Relentless Shrapnel
        { 4283, "Increases target's damage taken by 10%." }, //Shield Smite
        { 3029, "Increases target's damage taken by 10%." }, //Onslaught
        { 1406, "Increases target's damage taken by 10%." }, //Chain Stratagem
        { 1451, "Increases target's damage taken by 10%." }, //Lord of Crowns
        { 3113, "Increases target's damage taken by 10%." }, //Toxikon
        { 4303, "Increases target's damage taken by 10%." }, //Dokumori
        { 4111, "Increases target's damage taken by 10%, while reducing HP recovered by healing actions by 15%." }, //Clawed Muse
        { 3202, "Increases damage the samurai deals to this target by 25%." }, //Kuzushi
        { 4306, "Increases damage the samurai deals to this target by 15%." }, //Debana
        { 3242, "Increases damage the red mage deals to target by 15% while lowering damage taken from target by 15%." }, //Monomachy
        { 4099, "Increases damage the viper deals to this target by 25%." }, //Noxious Gnash
        { 3177, "Increases damage dealt by 25% and damage suffered by 15%." }, //Life of the Dragon
        { 3105, "Increases damage dealt and healing potency by 30%.\nEffect is reduced by 10% every 5 seconds." }, //Celestial River
        { 3145, "Increases damage dealt by 10% and movement speed by 25%.\nEffect also gradually fills the limit gauge when targets are in combat." }, //Heroes' Fantasia
        { 3139, "Increases damage dealt by 5%." }, //Frontline March
        { 4119, "Increases damage dealt by 10%." }, //Star Prism
        { 3093, "Increases damage dealt by 10%." }, //Desperate Measures
        { 2282, "Increases damage dealt by 8%, while reducing damage taken by 8%." }, //Embolden
        { 2022, "Increases damage dealt by 10%." }, //Saber Dance
        { 1991, "Increases damage dealt by 15%." }, //Sword Oath
        { 3042, "Increases damage dealt and healing potency by 10%, while also increasing movement speed by 25%." }, //No Mercy
        { 4109, "Increases damage dealt and healing potency by 20%." }, //Pom Muse
        { 3085, "Forcibly transforms target into a diminutive creature, preventing them from using actions other than Purify.\nIncreases target's damage taken by 20%." }, //Miracle of Nature
        { 4385, "Greatly increases player movement speed." }, //Swift Sprint
        { 2994, "Increases damage dealt." }, //Hardcore
        { 3054, "Reduces damage taken by 99% and grants immunity to Stun, Heavy, Bind, Silence, Deep Freeze, and knockback and draw-in effects.\nMovement speed is reduced by 33% for the duration of this effect." }, //Guard
        { 3673, "Reduces damage taken by 99% and grants immunity to Stun, Heavy, Bind, Silence, Deep Freeze, and knockback and draw-in effects.\nMovement speed is reduced by 33% for the duration of this effect.\nShield Smite and Chain Stratagem halve the defensive bonus of Guard." }, //Guard, halved
    };

    public const string GuardTip = "Reduces damage taken by 99% and grants immunity to Stun, Heavy, Bind, Silence, Deep Freeze, and knockback and draw-in effects.\nDuration: 4s\nRecast: 30s";
    public const string GuardianTip = "Rush to a target party member's side.\nAdditional Effect: Take all damage intended for the targeted party member\nDuration: 8s\nRecast: 30s";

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
