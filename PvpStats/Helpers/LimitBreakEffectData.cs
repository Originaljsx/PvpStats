using PvpStats.Types.Action;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace PvpStats.Helpers;

//limit breaks that are an animation. images/models has their frames from above, left to right and top to bottom
public static class LimitBreakEffectData {
    public const float FramesPerSecond = 15f;
    //Demi-Bahamut and Demi-Phoenix use theirs a second after they're summoned
    private const float PetDelaySeconds = 1f;

    public enum Place {
        Player,
        Target,
        Pet,
    }

    //the range is shown until everyone in it is hit. Width is of a frame, in yalms
    //stops moving with the player or target at LandsAfter. Turns: points the way the player faces by then. Until: ends early with this action
    public readonly record struct Effect(string Name, string Image, float Width, int Frames, int Columns, float Radius = 0, float RangeSeconds = 0, float After = 0, Place On = Place.Player,
        float LandsAfter = float.PositiveInfinity, bool Turns = false, LimitBreak? Until = null, string Tip = "") {
        public float Seconds => Frames / FramesPerSecond;

        public int FrameNumber(float time) => Math.Clamp((int)(time * FramesPerSecond), 0, Frames - 1);

        public (Vector2 Min, Vector2 Max) Frame(int frame) {
            Vector2 size = new(1f / Columns, 1f / ((Frames + Columns - 1) / Columns));
            var min = new Vector2(frame % Columns, frame / Columns) * size;
            return (min, min + size);
        }
    }

    //Megaflare and Everlasting Flight, by what summons the pet
    public static readonly Dictionary<uint, uint> PetActions = new() {
        { (uint)LimitBreak.SummonBahamut, (uint)LimitBreak.Megaflare },
        { (uint)LimitBreak.SummonPhoenix, (uint)LimitBreak.EverlastingFlight },
    };

    public static readonly Dictionary<uint, Effect[]> Effects = new() {
        { (uint)LimitBreak.Phalanx, [new("Phalanx", "phalanx", 42f, 45, 7)] },
        { (uint)LimitBreak.PrimalScream, [new("Primal Scream", "primalscream", 36f, 34, 6, LandsAfter: 1.16f, Turns: true)] },
        { (uint)LimitBreak.Eventide, [new("Eventide", "eventide", 66f, 58, 8, LandsAfter: 1.07f, Turns: true)] },
        { (uint)LimitBreak.RelentlessRush, [new("Relentless Rush", "relentlessrush", 22f, 60, 8, Radius: 6f, RangeSeconds: 4f, Until: LimitBreak.TerminalTrigger, Tip: "Relentless Rush\nUnleashes a flurry of blade strikes on nearby enemies, dealing damage over time with a potency of 4,500 and reducing damage taken by 25% until effect expires.\nAdditional Effect: Afflicts target with Relentless Shrapnel, increasing target's damage taken by 5%")] },
        { (uint)LimitBreak.TerminalTrigger, [new("Terminal Trigger", "terminaltrigger", 20f, 40, 7, Radius: 6f, RangeSeconds: 1.3f, Tip: "Terminal Trigger\nDelivers an attack with a potency of 12,000 to all nearby enemies.\nAdditional Effect: Stun for 3s")] },
        { (uint)LimitBreak.AfflatusPurgation, [new("Afflatus Purgation", "purgation", 84f, 51, 8, LandsAfter: 0.89f, Turns: true)] },
        { (uint)LimitBreak.CelestialRiver, [new("Celestial River", "celestialriver", 36f, 82, 10, Radius: 15f, RangeSeconds: 2.5f, LandsAfter: 1.15f, Tip: "Celestial River\nIncreases damage dealt and healing potency of self and nearby party members by 30%, while reducing damage dealt by nearby enemies by 30%.\nEffect is reduced by 10% every 5 seconds.")] },
        { (uint)LimitBreak.FinalFantasia, [new("Final Fantasia", "finalfantasia", 20f, 58, 8)] },
        { (uint)LimitBreak.MarksmansSpite, [new("Marksman's Spite", "marksmansspite", 20f, 55, 8, On: Place.Target)] },
        { (uint)LimitBreak.Contradance, [new("Contradance", "contradance", 36f, 52, 8, Radius: 15f, RangeSeconds: 2.15f, Tip: "Contradance\nAfflicts nearby enemies with Seduced.\nSeduced Effect: Renders targets unable to act of their own volition\nDuration: 2s\nDamage dealt by the dancer extends the effect duration by 2s. This effect can only be extended once.")] },
        { (uint)LimitBreak.Meteodrive, [new("Meteodrive", "meteodrive", 20f, 55, 8, On: Place.Target)] },
        { (uint)LimitBreak.SkyHigh, [new("Sky High", "skyhigh", 16f, 30, 6, LandsAfter: 0.2f)] },
        { (uint)LimitBreak.SkyShatter, [new("Sky Shatter", "skyshatter", 24f, 41, 7, Radius: 10f, RangeSeconds: 1.2f, LandsAfter: 0.2f, Tip: "Sky Shatter\nDelivers an attack with a potency of 16,000 to all nearby enemies.\nPotency is doubled when targets are within 5 yalms.\nAdditional Effect: Creates a barrier around self that absorbs damage equivalent to a heal of 24,000 potency")] },
        { (uint)LimitBreak.SeitonTenchu, [new("Seiton Tenchu", "seitontenchu", 20f, 34, 6, On: Place.Target)] },
        { (uint)LimitBreak.SeitonTenchu2, [new("Seiton Tenchu", "seitontenchu", 20f, 34, 6, On: Place.Target)] },
        { (uint)LimitBreak.Zantetsuken, [new("Zantetsuken", "zantetsuken", 26f, 52, 8, On: Place.Target)] },
        { (uint)LimitBreak.TenebraeLemurum, [new("Tenebrae Lemurum", "tenebraelemurum", 28f, 69, 9, Radius: 10f, RangeSeconds: 2f, LandsAfter: 0.62f, Tip: "Tenebrae Lemurum\nAfflicts nearby enemies with Hysteria.\nHysteria Effect: Afflicted enemies are unable to act of their own free will\nDuration: 2s")] },
        { (uint)LimitBreak.SoulResonance, [new("Soul Resonance", "soulresonance", 12f, 45, 7)] },
        { (uint)LimitBreak.SummonBahamut, [
            new("Summon Bahamut", "bahamut", 16f, 67, 9),
            new("Megaflare", "megaflare", 44f, 60, 8, Radius: 15f, RangeSeconds: 2.15f, After: PetDelaySeconds, On: Place.Pet, Tip: "Megaflare\nDeals unaspected damage with a potency of 20,000 to all nearby enemies."),
        ] },
        { (uint)LimitBreak.SummonPhoenix, [
            new("Summon Phoenix", "phoenix", 14f, 36, 6),
            new("Everlasting Flight", "everlastingflight", 40f, 60, 8, Radius: 15f, RangeSeconds: 2.15f, After: PetDelaySeconds, On: Place.Pet, Tip: "Everlasting Flight\nGradually restores own HP and the HP of all nearby party members.\nCure Potency: 4,000\nDuration: 18s\nAdditional Effect: Restores HP when HP falls below 25% or upon effect duration expiration\nCure Potency: 16,000"),
        ] },
        { (uint)LimitBreak.WorldSwallower, [new("World-swallower", "worldswallower", 18f, 25, 5, On: Place.Target)] },
        { (uint)LimitBreak.SouthernCross, [new("Southern Cross", "southerncross", 46f, 45, 7, On: Place.Target, LandsAfter: 0.93f, Turns: true)] },
        { (uint)LimitBreak.Seraphism, [new("Seraphism", "seraphism", 60f, 50, 8)] },
    };
}
