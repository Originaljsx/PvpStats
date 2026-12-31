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

    private static readonly Circle Mesotes = new("Mesotes", 5f, 15.1f, 3118, "Mesotes: the sage's party takes no damage inside, except from enemies with Lype. Enemies inside get Lype, damage over time. The sage can move it once.");

    public static readonly Dictionary<uint, Circle> Circles = new() {
        { (uint)LimitBreak.Mesotes, Mesotes },
        { (uint)LimitBreak.Mesotes2, Mesotes },
        { (uint)LimitBreak.AdventOfChocobastion, new("Chocobastion", 8f, 15.1f, 4116, "Chocobastion: the pictomancer's party takes 25% less damage and gets 25% more from healing inside.") },
        { SummonSeraph, new("Seraph", 15f, 18.9f, 3095, "Seraph: the scholar's party gets 10% more from healing actions inside. Seraph also casts Seraphic Veil on party members within 30 yalms.") },
        { BishopAutoturret, new("Bishop", 5f, 9.45f, 3155, "Bishop Autoturret: about every 2 seconds it hits enemies inside and gives the machinist's party members inside a barrier.") },
        { Doton, new("Doton", 5f, 10.1f, 3187, "Doton: damages enemies who enter. The ninja takes 15% less damage inside.") },
        { SaltedEarth, new("Salted Earth", 5f, 10.1f, 3036, "Salted Earth: damage over time to enemies inside. The dark knight recovers HP and takes 20% less damage inside. Salt and Darkness hits and binds enemies in it.") },
    };
}
