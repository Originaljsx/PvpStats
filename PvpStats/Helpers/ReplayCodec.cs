using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PvpStats.Helpers;

//packs replay samples. keep this free of game types, the tests compile it
internal static class ReplayCodec {
    public readonly record struct PlayerSample(float Time, float X, float Z, float Rotation, uint Hp, uint Mp, byte Shield);
    public readonly record struct CrystalSample(float Time, float X, float Z);

    public readonly record struct UseSample(float Time, uint ActionId);

    public const int PlayerSampleSize = 11;
    public const int CrystalSampleSize = 6;
    public const int UseSampleSize = 4;
    //time in 0.1s, position in 1/50 yalm
    private const float TimeScale = 10f;
    private const float PositionScale = 50f;

    private static short Pack(float position) => (short)Math.Clamp(MathF.Round(position * PositionScale), short.MinValue, short.MaxValue);
    public static ushort PackTime(float seconds) => (ushort)Math.Clamp(MathF.Round(seconds * TimeScale), 0, ushort.MaxValue);

    public static void Write(BinaryWriter writer, PlayerSample sample) {
        writer.Write(PackTime(sample.Time));
        writer.Write(Pack(sample.X));
        writer.Write(Pack(sample.Z));
        writer.Write((sbyte)Math.Clamp(MathF.Round(sample.Rotation / MathF.PI * 127f), -127, 127));
        //rounded up, or 1 HP would be a knockout
        writer.Write((ushort)Math.Min((sample.Hp + 1) / 2, ushort.MaxValue));
        writer.Write((byte)Math.Min(sample.Mp / 100, 255));
        writer.Write(sample.Shield);
    }

    public static void Write(BinaryWriter writer, CrystalSample sample) {
        writer.Write(PackTime(sample.Time));
        writer.Write(Pack(sample.X));
        writer.Write(Pack(sample.Z));
    }

    public static void Write(BinaryWriter writer, UseSample sample) {
        writer.Write(PackTime(sample.Time));
        writer.Write((ushort)sample.ActionId);
    }

    public static List<PlayerSample> ReadPlayer(byte[]? data) {
        List<PlayerSample> samples = [];
        if(data == null) return samples;
        using var reader = new BinaryReader(new MemoryStream(data));
        for(int i = 0; i + PlayerSampleSize <= data.Length; i += PlayerSampleSize) {
            samples.Add(new(
                reader.ReadUInt16() / TimeScale,
                reader.ReadInt16() / PositionScale,
                reader.ReadInt16() / PositionScale,
                reader.ReadSByte() / 127f * MathF.PI,
                reader.ReadUInt16() * 2u,
                reader.ReadByte() * 100u,
                reader.ReadByte()));
        }
        return samples;
    }

    //1 HP was saved as 0 until 2.8.0.74, seen under Undead Redemption. only a 0 with a knockout is one
    public static List<PlayerSample> ReadPlayer(byte[]? data, IEnumerable<float> knockouts) {
        var samples = ReadPlayer(data);
        for(int i = 0; i < samples.Count; i++) {
            if(samples[i].Hp > 0) continue;
            int from = i;
            while(i < samples.Count && samples[i].Hp == 0) i++;
            float until = i < samples.Count ? samples[i].Time : float.MaxValue;
            //either can come first, by up to 0.3s
            float knockout = knockouts.Where(x => x > samples[from].Time - 0.5f && x < until).DefaultIfEmpty(float.MaxValue).Min();
            for(int j = from; j < i && samples[j].Time < knockout - 0.5f; j++) samples[j] = samples[j] with { Hp = 1 };
        }
        return samples;
    }

    public static List<CrystalSample> ReadCrystal(byte[]? data) {
        List<CrystalSample> samples = [];
        if(data == null) return samples;
        using var reader = new BinaryReader(new MemoryStream(data));
        for(int i = 0; i + CrystalSampleSize <= data.Length; i += CrystalSampleSize) {
            samples.Add(new(reader.ReadUInt16() / TimeScale, reader.ReadInt16() / PositionScale, reader.ReadInt16() / PositionScale));
        }
        return samples;
    }

    public static List<UseSample> ReadUses(byte[]? data) {
        List<UseSample> samples = [];
        if(data == null) return samples;
        using var reader = new BinaryReader(new MemoryStream(data));
        for(int i = 0; i + UseSampleSize <= data.Length; i += UseSampleSize) {
            samples.Add(new(reader.ReadUInt16() / TimeScale, reader.ReadUInt16()));
        }
        return samples;
    }

    //last sample at or before time, or -1
    public static int IndexAt<T>(List<T> samples, float time, Func<T, float> timeOf) {
        int low = 0, high = samples.Count - 1, found = -1;
        while(low <= high) {
            int mid = (low + high) / 2;
            if(timeOf(samples[mid]) <= time) {
                found = mid;
                low = mid + 1;
            } else {
                high = mid - 1;
            }
        }
        return found;
    }
}
