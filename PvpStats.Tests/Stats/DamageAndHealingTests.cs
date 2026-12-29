using PvpStats.Helpers;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static PvpStats.Helpers.MitigationData;

namespace PvpStats.Tests.Stats;

public class MitigationTests {
    private const uint Attacker = 1, Target = 2, Ally = 3;
    private const uint Protect = 1415, Phalanx = 3210, HorridRoar = 3179, CelestialTide = 3106;

    private static List<Share> Split(double damage, StatusOn[] onTarget, StatusOn[]? onAttacker = null) {
        List<Share> shares = [new(9, 9, 9)]; //whatever was there from the hit before is cleared
        MitigationData.Split(damage, Attacker, Target, onTarget, onAttacker, shares);
        return shares;
    }

    [Fact]
    public void One_status_prevented_the_difference_with_the_full_hit() {
        //10,000 less 10% is 9,000
        var share = Assert.Single(Split(9_000, [new(Protect, Ally, 0)]));
        Assert.Equal((Ally, Protect), (share.Source, share.StatusId));
        Assert.Equal(1_000, share.Amount, 6);
    }

    [Fact]
    public void Several_multiply_and_the_split_does_not_depend_on_their_order() {
        StatusOn a = new(Protect, Ally, 0), b = new(Phalanx, Target, 0);
        var shares = Split(6_030, [a, b]);
        Assert.Equal(6_030 / (0.9 * 0.67) - 6_030, shares.Sum(x => x.Amount), 6);
        Assert.True(shares.Single(x => x.StatusId == Phalanx).Amount > shares.Single(x => x.StatusId == Protect).Amount);
        var turned = Split(6_030, [b, a]);
        foreach(var share in shares) Assert.Equal(share.Amount, turned.Single(x => x.StatusId == share.StatusId).Amount, 6);
    }

    [Fact]
    public void Guard_gets_nothing_for_a_hit_that_ignored_it() {
        Assert.Equal(99_000, Assert.Single(Split(1_000, [new(Guard, Target, 0)])).Amount, 3);
        Assert.Empty(Split(GuardIgnoredAbove + 1, [new(Guard, Target, 0)]));
        //halved Guard lets large hits through
        Assert.Equal(20_000, Assert.Single(Split(20_000, [new(GuardHalved, Target, 0)])).Amount, 6);
    }

    [Fact]
    public void Debuffs_on_the_attacker_count_only_there() {
        Assert.Equal(5_000, Assert.Single(Split(5_000, [], [new(HorridRoar, Target, 0)])).Amount, 6);
        Assert.Empty(Split(5_000, [new(HorridRoar, Attacker, 0)]));
        Assert.Empty(Split(5_000, [], [new(Protect, Ally, 0)]));
        //lowers only what is done to whoever used it
        Assert.Empty(Split(5_000, [], [new(HorridRoar, Ally, 0)]));
    }

    [Theory]
    [InlineData(0, 0.10)]
    [InlineData(1, 0.10)]
    [InlineData(3, 0.30)]
    public void Stacks_add_up(int stacks, double reduction) =>
        Assert.Equal(1_000 / (1 - reduction) - 1_000, Assert.Single(Split(1_000, [], [new(CelestialTide, Ally, stacks)])).Amount, 6);

    [Fact]
    public void Nothing_comes_from_no_damage_or_an_unknown_status() {
        Assert.Empty(Split(0, [new(Protect, Ally, 0)]));
        Assert.Empty(Split(5_000, [new(1, Ally, 0)]));
    }

    [Fact]
    public void Tells_nullified_hits_from_absorbed_ones() {
        Assert.True(IsNullified(0x01, 0));
        Assert.True(IsNullified(0x21, 0));
        Assert.False(IsNullified(0x01, 100));
        Assert.False(IsNullified(0x00, 0));
        Assert.True(IsPlainHit(0x20, 100));
        Assert.False(IsPlainHit(0x05, 100));
        Assert.False(IsPlainHit(0x00, 0));
    }

    [Fact]
    public void Every_known_reduction_is_a_share_of_the_hit() =>
        Assert.All(Statuses, x => Assert.InRange(x.Value.Reduction, 0.01, 0.99));
}

public class AmplificationTests {
    private const uint Attacker = 1, Ally = 3, Other = 4;
    private const uint Toxikon = 3113, ChainSaw = 3154, FrontlineMarch = 3139, CelestialRiver = 3105;

    private static List<Share> Split(double damage, StatusOn[] onTarget, StatusOn[]? onAttacker = null) {
        List<Share> shares = [];
        AmplificationData.Split(damage, Attacker, onTarget, onAttacker, shares);
        return shares;
    }

    [Fact]
    public void One_status_added_the_difference_with_the_plain_hit() {
        var share = Assert.Single(Split(11_000, [new(Toxikon, Ally, 0)]));
        Assert.Equal((Ally, Toxikon), (share.Source, share.StatusId));
        Assert.Equal(1_000, share.Amount, 6);
    }

    [Fact]
    public void Several_multiply() {
        var shares = Split(12_600, [new(ChainSaw, Ally, 0)], [new(FrontlineMarch, Other, 0)]);
        Assert.Equal(12_600 - 12_600 / (1.2 * 1.05), shares.Sum(x => x.Amount), 6);
        Assert.Equal(2, shares.Count);
    }

    [Fact]
    public void The_attackers_own_part_is_left_out_but_still_taken_off_the_rest() {
        var both = Split(12_600, [new(ChainSaw, Ally, 0)], [new(FrontlineMarch, Other, 0)]);
        var share = Assert.Single(Split(12_600, [new(ChainSaw, Ally, 0)], [new(FrontlineMarch, Attacker, 0)]));
        Assert.Equal(both.Single(x => x.StatusId == ChainSaw).Amount, share.Amount, 6);
        Assert.Empty(Split(11_000, [new(Toxikon, 0, 0)]));
    }

    [Fact]
    public void Counts_stacks_and_the_right_side_only() {
        Assert.Equal(3_000, Assert.Single(Split(13_000, [], [new(CelestialRiver, Ally, 3)])).Amount, 6);
        Assert.Empty(Split(13_000, [new(CelestialRiver, Ally, 3)]));
        Assert.Empty(Split(0, [new(Toxikon, Ally, 0)]));
    }
}

public class HealingTests {
    [Fact]
    public void Works_out_what_healing_reductions_took() {
        //a 16,000 Recuperate lands for 13,600 under one and 11,560 under two
        Assert.Equal(2_400, HealingData.Reduced(13_600, 1), 6);
        Assert.Equal(4_440, HealingData.Reduced(11_560, 2), 6);
        Assert.Equal(0, HealingData.Reduced(16_000, 0));
    }

    [Fact]
    public void Can_leave_out_what_every_job_has() {
        Dictionary<uint, double> sources = new() { [HealingData.Recuperate] = 100, [HealingData.Elixir] = 20, [29224] = 3 };
        Assert.Equal(120, HealingData.CommonShare(sources));
        Assert.Equal(123, HealingData.Effective(sources, true));
        Assert.Equal(3, HealingData.Effective(sources, false));
        Assert.Equal(0, HealingData.Effective(null, true));
    }
}
