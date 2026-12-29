using PvpStats.Helpers;
using PvpStats.Managers.Game;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PvpStats.Tests.Stats;

//The shield bar is a whole percentage that the tracker takes as half a percent more, so with
//100,000 max HP a bar of 10 is a shield of 10,500.
public class ShieldTrackerTests {
    private const uint Target = 1, Giver = 2, OtherGiver = 3;
    private const uint Galvanize = 3087, BlackestNight = 1308, TemperaCoat = 4114, TemperaGrassa = 4115, Haima = 3110, Haimatinon = 3111;
    private const uint MaxHp = 100_000;

    private readonly ShieldTracker _tracker;
    private readonly List<(uint Giver, uint Status)> _applied = [];
    private readonly List<(uint Giver, uint Status, double Amount)> _given = [];
    private readonly List<(uint Target, uint Giver, uint Status, double Amount)> _absorbed = [];

    public ShieldTrackerTests() {
        _tracker = new(ShieldData.IsBarrier, ShieldData.Priority, ShieldData.RestoredBy) {
            OnApplied = (giver, status) => _applied.Add((giver, status)),
            OnGiven = (giver, status, amount) => _given.Add((giver, status, amount)),
            OnAbsorbed = (target, giver, status, amount) => _absorbed.Add((target, giver, status, amount)),
        };
    }

    private void Frame(byte bar, double delta = 0.1, uint hp = MaxHp, bool count = true, params ShieldTracker.StatusState[] statuses) =>
        _tracker.Update(Target, MaxHp, hp, bar, statuses, delta, count);

    private static ShieldTracker.StatusState On(uint id, uint giver = Giver, float remaining = 15, ushort stacks = 0) => new(id, giver, remaining, stacks);

    private double Given(uint status, uint giver = Giver) => _given.Where(x => x.Status == status && x.Giver == giver).Sum(x => x.Amount);
    private double Absorbed(uint status, uint giver = Giver) => _absorbed.Where(x => x.Status == status && x.Giver == giver).Sum(x => x.Amount);

    [Fact]
    public void Credits_the_giver_and_counts_all_of_a_broken_shield_as_absorbed() {
        Frame(0);
        Frame(10, statuses: On(Galvanize));
        Frame(4, statuses: On(Galvanize, remaining: 14));
        Assert.Equal(10_500, Given(Galvanize), 3);
        Assert.Equal(6_000, Absorbed(Galvanize), 3);

        Frame(0);
        Assert.Equal([(Giver, Galvanize)], _applied);
        Assert.Equal(10_500, Absorbed(Galvanize), 3);
        Assert.All(_absorbed, x => Assert.Equal(Target, x.Target));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Links_a_shield_to_its_status_when_they_are_seen_a_moment_apart(bool barFirst) {
        Frame(0);
        if(barFirst) Frame(10);
        else Frame(0, statuses: On(Galvanize));
        Frame(10, 0.3, statuses: On(Galvanize));
        Assert.Equal(10_500, Given(Galvanize), 3);
        Assert.Empty(_absorbed);
    }

    [Fact]
    public void A_shield_that_times_out_was_not_absorbed() {
        Frame(10, statuses: On(Galvanize));
        Frame(10, statuses: On(Galvanize, remaining: 0.2f));
        Frame(0);
        Assert.Equal(10_500, Given(Galvanize), 3);
        Assert.Empty(_absorbed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dying_with_a_shield_up_absorbs_nothing(bool statusStays) {
        Frame(10, statuses: On(Galvanize));
        Frame(0, hp: 0, statuses: statusStays ? [On(Galvanize)] : []);
        Assert.Empty(_absorbed);
    }

    [Fact]
    public void A_hit_eats_shields_by_priority_not_by_age() {
        Frame(10, statuses: On(Galvanize));
        Frame(20, statuses: [On(Galvanize), On(BlackestNight, OtherGiver)]);
        Assert.Equal(10_000, Given(BlackestNight, OtherGiver), 3);

        Frame(15, statuses: [On(Galvanize), On(BlackestNight, OtherGiver)]);
        Assert.Equal(5_000, Absorbed(BlackestNight, OtherGiver), 3);
        Assert.Equal(0, Absorbed(Galvanize), 3);

        //more than is left of the first one: the rest comes off the other
        Frame(5, statuses: On(Galvanize));
        Assert.Equal(10_000, Absorbed(BlackestNight, OtherGiver), 3);
        Assert.Equal(5_000, Absorbed(Galvanize), 3);
    }

    [Fact]
    public void A_shield_without_a_known_status_is_absorbed_for_nobody() {
        Frame(10);
        Frame(0);
        Assert.Empty(_given);
        var (target, giver, status, amount) = Assert.Single(_absorbed);
        Assert.Equal((Target, 0u, 0u), (target, giver, status));
        Assert.Equal(10_500, amount, 3);
    }

    [Fact]
    public void Each_stack_Haima_spends_is_one_shield_absorbed_and_one_more_given() {
        Frame(10, statuses: [On(Haima), On(Haimatinon, stacks: 4)]);
        Frame(10, statuses: [On(Haima, remaining: 14), On(Haimatinon, remaining: 14, stacks: 2)]);
        Assert.Equal(3 * 10_500, Given(Haima), 3);
        Assert.Equal(2 * 10_500, Absorbed(Haima), 3);
        Assert.Equal(3, _applied.Count(x => x.Status == Haima));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_is_left_of_a_swapped_shield_was_not_absorbed(bool toldFirst) {
        Frame(20, statuses: On(TemperaCoat));
        if(toldFirst) _tracker.Replaced(Target, TemperaCoat);
        Frame(0);
        if(!toldFirst) _tracker.Replaced(Target, TemperaCoat);
        Frame(10, statuses: On(TemperaGrassa));
        Assert.Equal(0, Absorbed(TemperaCoat), 3);
        Assert.Equal(20_500, Given(TemperaCoat), 3);
        Assert.Equal(10_500, Given(TemperaGrassa), 3);
    }

    [Fact]
    public void Reports_nothing_once_the_match_is_over() {
        Frame(10, count: false, statuses: On(Galvanize));
        Frame(0, count: false);
        Assert.Empty(_applied);
        Assert.Empty(_given);
        Assert.Empty(_absorbed);
    }

    [Fact]
    public void Follows_each_player_apart() {
        _tracker.Update(1, MaxHp, MaxHp, 10, [On(Galvanize)], 0.1, true);
        _tracker.Update(9, 2 * MaxHp, MaxHp, 10, [On(Galvanize)], 0.1, true);
        _tracker.Update(9, 2 * MaxHp, MaxHp, 0, [], 0.1, true);
        Assert.Equal(10_500 + 21_000, Given(Galvanize), 3);
        var absorbed = Assert.Single(_absorbed);
        Assert.Equal(9u, absorbed.Target);
        Assert.Equal(21_000, absorbed.Amount, 3);
    }
}

public class ShieldHitsTests {
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private const uint Target = 1;
    private readonly ShieldHits _hits = new();

    [Fact]
    public void Picks_the_hit_that_did_as_much_as_the_HP_lost() {
        _hits.Update(Target, 50_000, Now.AddSeconds(-0.2));
        _hits.Add(Target, 7, 0, Now.AddSeconds(-0.1));
        _hits.Add(Target, 8, 4_000, Now.AddSeconds(-0.1));
        _hits.Update(Target, 46_000, Now);
        Assert.Equal(8u, _hits.Attacker(Target, Now));
        Assert.Equal(8u, _hits.LastAttacker(Target));
    }

    [Fact]
    public void Picks_a_hit_that_did_nothing_when_no_HP_was_lost() {
        _hits.Update(Target, 50_000, Now.AddSeconds(-0.2));
        _hits.Add(Target, 7, 0, Now.AddSeconds(-0.1));
        _hits.Add(Target, 8, 4_000, Now.AddSeconds(-0.1));
        _hits.Update(Target, 50_000, Now);
        Assert.Equal(7u, _hits.Attacker(Target, Now));
    }

    [Fact]
    public void Knows_nobody_without_a_recent_hit() {
        _hits.Add(Target, 7, 0, Now.AddSeconds(-3));
        _hits.Update(Target, 50_000, Now);
        Assert.Equal(0u, _hits.Attacker(Target, Now));
        Assert.Equal(0u, _hits.Attacker(99, Now));
    }
}
