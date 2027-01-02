using PvpStats.Types.Action;
using System.Collections.Generic;

namespace PvpStats.Helpers;

//actions that leave a circle on the ground. Status is what the caster has while it's up
public static class PersistentAreaEffectData {
    //max duration, from combat logs (Dec 2026). moving Mesotes doesn't reset it
    public readonly record struct Circle(string Name, float Radius, float Seconds, uint Status, string Tip);

    public const uint SummonSeraph = 29237;
    public const uint BishopAutoturret = 29412;
    public const uint Doton = 29514;
    public const uint SaltedEarth = 29094;

    //the rest are abilities
    public static bool IsLimitBreak(uint id) => id is (uint)LimitBreak.Mesotes or (uint)LimitBreak.Mesotes2 or (uint)LimitBreak.AdventOfChocobastion;

    //pictures in images/models. Mesotes is orange for enemies in the game, but always blue here
    public static string Model(uint id, bool friendly) => id switch {
        (uint)LimitBreak.AdventOfChocobastion => "chocobastion",
        SummonSeraph => "seraph",
        BishopAutoturret => "bishop",
        Doton => "doton",
        SaltedEarth => "saltpuddle",
        _ => "mesotes",
    };

    //plays over the picture when it's placed, and again when Mesotes is moved
    public static LimitBreakEffectData.Effect? Placed(uint id, bool friendly) => id switch {
        (uint)LimitBreak.Mesotes or (uint)LimitBreak.Mesotes2 => new("Mesotes", "mesotesplaced", 22f, 44, 7),
        SaltedEarth => new("Salted Earth", friendly ? "saltblueplaced" : "saltredplaced", 20f, 35, 6),
        _ => null,
    };

    //seconds until the picture under that is fully there
    public const float AppearFrom = 0.4f;
    public const float AppearUntil = 1f;
    //Mesotes, radians per second
    public const float Spin = 0.315f;

    //the lightning of Salted Earth, pictures that fade into each other
    public const int Lights = 8;
    public const float LightSeconds = 1f / 3;
    public static LimitBreakEffectData.Effect Light(bool friendly) => new("Salted Earth", friendly ? "saltbluelight" : "saltredlight", 10f, Lights, 4);

    //the rest stand in the middle of their circle
    public static bool FillsCircle(string model) => model is "mesotes" or "doton" or "saltpuddle";

    private static readonly Circle Mesotes = new("Mesotes", 5f, 15.1f, 3118, "Mesotes\nParty members inside: Negates all damage from enemies who are not under the effect of Lype.\nEnemies inside: Lype, damage over time with a potency of 9,000.\nThe barrier can be relocated once before its effect expires.");

    public static readonly Dictionary<uint, Circle> Circles = new() {
        { (uint)LimitBreak.Mesotes, Mesotes },
        { (uint)LimitBreak.Mesotes2, Mesotes },
        { (uint)LimitBreak.AdventOfChocobastion, new("Chocobastion", 8f, 15.1f, 4116, "Chocobastion\nReduces damage taken by 25% while increasing HP recovered by healing actions by 25% for self and all party members within the area.") },
        { SummonSeraph, new("Seraph", 15f, 18.9f, 3095, "Seraph\nAutomatically casts Seraphic Veil on party members within 30 yalms.\nAutomatically grants Seraphic Illumination to party members within 15 yalms.\nSeraphic Illumination Effect: Increases HP recovery via healing actions on self by 10%") },
        { BishopAutoturret, new("Bishop", 5f, 9.45f, 3155, "Bishop Autoturret\nDeploys an area of effect battle turret which will deliver auto-attacks to enemies within range with a potency of 8,000.\nAdditional Effect: Creates a barrier that absorbs damage equivalent to a heal of 8,000 potency") },
        { Doton, new("Doton", 5f, 10.1f, 3187, "Doton\nCreates a patch of corrupted earth, dealing damage with a potency of 3,000 to any enemies who enter.\nReduces the ninja's damage taken by 15% while standing in the patch.") },
        { SaltedEarth, new("Salted Earth", 5f, 10.1f, 3036, "Salted Earth\nCreates a patch of salted earth, dealing unaspected damage over time to any enemies inside.\nPotency: 5,000\nAdditional Effect: Gradually restores the dark knight's HP and reduces damage taken by 20% while standing in the patch") },
    };
}
