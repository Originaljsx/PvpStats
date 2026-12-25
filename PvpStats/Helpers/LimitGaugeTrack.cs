using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PvpStats.Helpers;

/// <summary>
/// Everyone's limit gauge over a match. Your own is read exactly; the other nine
/// come from the bars in the game's team lists. Those are only kept if your own bar
/// there agrees with your exact gauge, so a changed game layout records nothing
/// rather than wrong values. No game dependencies.
/// </summary>
internal sealed class LimitGaugeTrack {
    public readonly record struct Sample(float Time, byte Percent);

    public const int SampleSize = 3;
    //a bar is about 40 pixels wide and catches up with the real value a moment late
    private const int Tolerance = 8;
    private const int MinimumChecks = 25;
    private const float MinimumAgreement = 0.8f;

    private readonly Dictionary<string, List<Sample>> _exact = [];
    private readonly Dictionary<string, List<Sample>> _bars = [];

    public int Checks { get; private set; }
    public int Agreed { get; private set; }
    //an empty or stuck bar would agree with an empty gauge, so it also has to be seen partly full
    private int _partial;
    public bool BarsTrusted => Checks >= MinimumChecks && _partial >= MinimumChecks / 5 && Agreed >= Checks * MinimumAgreement;

    /// <summary>
    /// How full a bar is, from its two layers: the frame and the fill inside it.
    /// The fill is hidden when empty. Null if neither is showing.
    /// </summary>
    public static byte? PercentOf(float? widthA, float? widthB) {
        float a = widthA ?? 0, b = widthB ?? 0;
        float frame = Math.Max(a, b);
        if(!float.IsFinite(a) || !float.IsFinite(b) || frame <= 2f) return null;
        return (byte)Math.Clamp(MathF.Round(Math.Min(a, b) / frame * 100f), 0, 100);
    }

    /// <summary>Whether a name in the team list is this player, allowing for the game's shortened name settings.</summary>
    public static bool NameMatches(string shown, string fullName) {
        if(shown.Length == 0) return false;
        if(shown == fullName) return true;
        var parts = fullName.Split(' ');
        if(parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) return false;
        return shown == $"{parts[0][0]}. {parts[1]}" || shown == $"{parts[0]} {parts[1][0]}." || shown == $"{parts[0][0]}. {parts[1][0]}.";
    }

    public void AddExact(string alias, float time, byte percent) => Add(_exact, alias, time, percent);

    public void AddBar(string alias, float time, byte percent) => Add(_bars, alias, time, percent);

    /// <summary>Your own bar next to your exact gauge.</summary>
    public void Check(byte bar, byte exact) {
        Checks++;
        if(Math.Abs(bar - exact) > Tolerance) return;
        Agreed++;
        if(exact is > 2 * Tolerance and < 100 - Tolerance) _partial++;
    }

    private static void Add(Dictionary<string, List<Sample>> tracks, string alias, float time, byte percent) {
        if(!tracks.TryGetValue(alias, out var track)) {
            track = [];
            tracks[alias] = track;
        }
        if(track.Count > 0 && (track[^1].Percent == percent || ReplayCodec.PackTime(track[^1].Time) == ReplayCodec.PackTime(time))) return;
        track.Add(new(time, percent));
    }

    /// <summary>Player alias -> packed samples, or null if nothing was read.</summary>
    public Dictionary<string, byte[]>? Pack() {
        Dictionary<string, byte[]> packed = [];
        if(BarsTrusted) {
            foreach(var (alias, track) in _bars) packed[alias] = Write(track);
        }
        foreach(var (alias, track) in _exact) packed[alias] = Write(track);
        return packed.Count > 0 ? packed : null;
    }

    private static byte[] Write(List<Sample> track) {
        using var stream = new MemoryStream(track.Count * SampleSize);
        using var writer = new BinaryWriter(stream);
        foreach(var sample in track) {
            writer.Write(ReplayCodec.PackTime(sample.Time));
            writer.Write(sample.Percent);
        }
        writer.Flush();
        return stream.ToArray();
    }

    public static List<Sample> Read(byte[]? data) {
        List<Sample> samples = [];
        for(int i = 0; i + SampleSize <= (data?.Length ?? 0); i += SampleSize) {
            samples.Add(new(BitConverter.ToUInt16(data!, i) / 10f, data![i + 2]));
        }
        return samples;
    }
}
