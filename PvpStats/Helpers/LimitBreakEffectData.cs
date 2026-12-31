using PvpStats.Types.Action;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace PvpStats.Helpers;

//limit breaks that are an animation. images/models has their frames from above, left to right and top to bottom
public static class LimitBreakEffectData {
    public const float FramesPerSecond = 15f;
    //the dragoon still moves for about this long after the action
    public const float LandedSeconds = 0.2f;

    //the range is shown until everyone in it is hit. Width is of a frame, in yalms
    public readonly record struct Effect(string Name, string Image, float Width, int Frames, int Columns, float Radius = 0, float RangeSeconds = 0, bool FollowsPlayer = false, string Tip = "") {
        public float Seconds => Frames / FramesPerSecond;

        public (Vector2 Min, Vector2 Max) FrameAt(float time) {
            int frame = Math.Clamp((int)(time * FramesPerSecond), 0, Frames - 1);
            Vector2 size = new(1f / Columns, 1f / ((Frames + Columns - 1) / Columns));
            var min = new Vector2(frame % Columns, frame / Columns) * size;
            return (min, min + size);
        }
    }

    public static readonly Dictionary<uint, Effect> Effects = new() {
        { (uint)LimitBreak.Contradance, new("Contradance", "contradance", 36f, 52, 8, 15f, 2.15f, true, "Contradance: seduces enemies inside for 2 seconds once the dance ends. Damage from the dancer adds 2 more, once.") },
        { (uint)LimitBreak.SkyHigh, new("Sky High", "skyhigh", 16f, 30, 6) },
        { (uint)LimitBreak.SkyShatter, new("Sky Shatter", "skyshatter", 24f, 41, 7, 10f, 1.2f, false, "Sky Shatter: hits enemies inside, for double within 5 yalms. The dragoon gets a barrier.") },
    };
}
