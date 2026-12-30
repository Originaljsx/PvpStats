using PvpStats.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PvpStats.Tests.Stats;

public class ReplayStatusTests {
    private const uint Stun = 1343;
    private const uint Bind = 1345;
    private const uint Chiten = 1240;
    private const uint Sprint = 1342;

    private static List<(uint, float, float, float)> Of(ReplayStatusTracker tracker) =>
        [.. tracker.Copy().Select(x => (x.Id, MathF.Round(x.Start, 1), MathF.Round(x.End, 1), MathF.Round(x.Until, 1)))];

    [Fact]
    public void Keeps_when_a_status_was_removed_and_when_it_would_have_run_out() {
        ReplayStatusTracker tracker = new();
        tracker.See("a", 10f, [(Stun, 3f), (Sprint, 5f)]);
        tracker.See("a", 10.2f, [(Stun, 2.8f)]);
        tracker.See("a", 10.4f, []);
        tracker.See("a", 12f, [(Stun, 2f)]);
        Assert.Equal([(Stun, 10f, 10.2f, 13f), (Stun, 12f, 12f, 14f)], Of(tracker));
    }

    [Fact]
    public void Counts_a_stack_of_Hardcore_for_each_orb() {
        ReplayStatusTracker tracker = new();
        for(int i = 0; i < 100; i++) {
            float time = 10f + i * 0.2f;
            float until = time >= 15f ? 45f : 40f;
            if(time < 24.9f || time > 26f) tracker.See("a", time, [(ReplayStatusData.Hardcore, until - time)]);
            else tracker.See("a", time, []);
        }
        var statuses = tracker.Copy();
        Assert.Equal([0, 1, 2, 1], new[] { 9f, 12f, 20f, 27f }.Select(x => ReplayStatusData.StacksAt(statuses, ReplayStatusData.Hardcore, x)));
    }

    private static List<ReplayCodec.PlayerSample> Hp(params (float Time, uint Hp)[] samples) => [.. samples.Select(x => new ReplayCodec.PlayerSample(x.Time, 0, 0, 0, x.Hp, 0, 0))];

    [Fact]
    public void Guard_is_up_again_after_30s_or_a_knockout() {
        Assert.Equal([(10f, 40f), (40f, 70f)], ReplayStatusData.GuardCooldowns([40f, 10f], Hp((9f, 100))));
        Assert.Equal([(10f, 12f), (35f, 65f)], ReplayStatusData.GuardCooldowns([10f, 35f], Hp((5f, 0), (9f, 100), (12f, 0), (20f, 100))));
    }

    [Fact]
    public void Ending_Guard_early_by_pressing_it_again_is_not_another_use() {
        Assert.Equal([(10f, 40f)], ReplayStatusData.GuardCooldowns([10f, 12.5f], []));
    }

    [Fact]
    public void Starts_again_when_a_status_is_refreshed() {
        ReplayStatusTracker tracker = new();
        tracker.See("a", 10f, [(Bind, 2f)]);
        tracker.See("a", 11f, [(Bind, 3f)]);
        Assert.Equal([(Bind, 10f, 10f, 12f), (Bind, 11f, 11f, 14f)], Of(tracker));
    }

    [Fact]
    public void Waits_for_a_countdown_that_starts_late() {
        ReplayStatusTracker tracker = new();
        foreach(float time in new[] { 10f, 10.2f, 10.4f, 10.6f }) tracker.See("a", time, [(Chiten, -4f)]);
        tracker.See("a", 10.8f, [(Chiten, 3.8f)]);
        Assert.Equal([(Chiten, 10f, 10.8f, 14.6f)], Of(tracker));
    }

    [Fact]
    public void Keeps_players_apart() {
        ReplayStatusTracker tracker = new();
        tracker.See("a", 10f, [(Stun, 3f)]);
        tracker.See("b", 10f, [(Stun, 3f)]);
        tracker.See("b", 10.2f, []);
        tracker.See("a", 10.2f, [(Stun, 2.8f)]);
        Assert.Equal([(Stun, 10f, 10.2f, 13f), (Stun, 10f, 10f, 13f)], Of(tracker));
    }
}
