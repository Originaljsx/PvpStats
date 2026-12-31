using PvpStats.Helpers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Xunit;

namespace PvpStats.Tests.Stats;

public class ReplayCodecTests {
    [Fact]
    public void Reads_back_what_it_wrote() {
        using MemoryStream stream = new();
        using(BinaryWriter writer = new(stream, System.Text.Encoding.UTF8, true)) {
            ReplayCodec.Write(writer, new ReplayCodec.PlayerSample(12.3f, -45.5f, 120.02f, -1.5f, 61_500, 7_500, 33));
            ReplayCodec.Write(writer, new ReplayCodec.PlayerSample(12.4f, 0, 0, 0, 0, 0, 0));
        }
        var data = stream.ToArray();
        Assert.Equal(2 * ReplayCodec.PlayerSampleSize, data.Length);
        var samples = ReplayCodec.ReadPlayer(data);
        Assert.Equal(12.3f, samples[0].Time, 0.001f);
        Assert.Equal(-45.5f, samples[0].X, 0.011f);
        Assert.Equal(120.02f, samples[0].Z, 0.011f);
        Assert.Equal(-1.5f, samples[0].Rotation, 0.02f);
        Assert.Equal((61_500u, 7_500u, (byte)33), (samples[0].Hp, samples[0].Mp, samples[0].Shield));
        Assert.Equal(0u, samples[1].Hp);
        //truncated sample is dropped
        Assert.Single(ReplayCodec.ReadPlayer(data[..^1]));
        Assert.Empty(ReplayCodec.ReadPlayer(null));
    }

    private static byte[] Hps(params uint[] hps) {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        for(int i = 0; i < hps.Length; i++) ReplayCodec.Write(writer, new ReplayCodec.PlayerSample(i, 0, 0, 0, hps[i], 0, 0));
        return stream.ToArray();
    }

    [Fact]
    public void One_hp_is_not_a_knockout() => Assert.Equal([2u, 0u], ReplayCodec.ReadPlayer(Hps(1, 0)).Select(x => x.Hp));

    [Fact]
    public void Only_a_zero_with_a_knockout_is_one() =>
        Assert.Equal([5_000u, 1, 1, 500, 1, 0, 5_000], ReplayCodec.ReadPlayer(Hps(5_000, 0, 0, 500, 0, 0, 5_000), [5.2f]).Select(x => x.Hp));

    [Fact]
    public void Finds_the_sample_at_a_time() {
        List<float> times = [1, 2, 2, 5];
        Assert.Equal([-1, 0, 2, 2, 3], new[] { 0.5f, 1, 2, 4.9f, 9 }.Select(x => ReplayCodec.IndexAt(times, x, y => y)));
    }
}

public class LimitGaugeTests {
    [Fact]
    public void Keeps_the_bars_once_your_own_agrees_with_your_gauge() {
        LimitGaugeTrack track = new();
        track.AddExact("Me", 0, 40);
        track.AddBar("Someone", 0, 50);
        Assert.Equal(["Me"], track.Pack()!.Keys);
        //fill inset 10% on each side of the frame
        for(int i = 0; i <= 100; i += 2) track.Check((byte)(10 + i * 80 / 100), (byte)i);
        var packed = track.Pack()!;
        Assert.InRange(Assert.Single(LimitGaugeTrack.Read(packed["Someone"])).Percent, 45, 55);
        Assert.Equal(new LimitGaugeTrack.Sample(0, 40), Assert.Single(LimitGaugeTrack.Read(packed["Me"])));
    }

    [Fact]
    public void Drops_bars_that_do_not_follow_your_gauge() {
        LimitGaugeTrack track = new();
        track.AddBar("Someone", 0, 50);
        for(int i = 0; i <= 100; i += 2) track.Check(50, (byte)i);
        Assert.Null(track.Pack());
    }

    [Theory]
    [InlineData("Sarah Montcroix", true)]
    [InlineData("S. Montcroix", true)]
    [InlineData("Sarah M.", true)]
    [InlineData("S. M.", true)]
    [InlineData("Sarah", false)]
    [InlineData("", false)]
    public void Knows_shortened_names(string shown, bool matches) => Assert.Equal(matches, LimitGaugeTrack.NameMatches(shown, "Sarah Montcroix"));

    [Fact]
    public void Reads_a_bar_from_its_two_layers() {
        Assert.Equal((byte)25, LimitGaugeTrack.FilledOf(10, 40));
        Assert.Equal((byte)0, LimitGaugeTrack.FilledOf(null, 40));
        Assert.Null(LimitGaugeTrack.FilledOf(null, null));
        Assert.Null(LimitGaugeTrack.FilledOf(float.NaN, 40));
    }
}

public class MedicineKitTests {
    private static readonly Vector2[] Spots = [new(0, 0), new(30, 0)];

    [Fact]
    public void Matches_a_pickup_to_the_nearest_kit_that_is_there() {
        //second pickup is closer to kit 0, but that one is still on cooldown
        Assert.Equal([0, 1, 0, -1], MedicineKitData.Assign(Spots, [(30, new(2, 0)), (40, new(13, 0)), (60, new(1, 1)), (70, new(0, 100))]));
    }

    [Fact]
    public void Kits_are_far_enough_apart_to_tell() {
        foreach(var (map, spots) in MedicineKitData.Spots) {
            for(int i = 0; i < spots.Length; i++) {
                for(int j = 0; j < i; j++) Assert.True(Vector2.Distance(spots[i], spots[j]) >= 28, $"{map}: {i} and {j}");
            }
        }
    }
}
