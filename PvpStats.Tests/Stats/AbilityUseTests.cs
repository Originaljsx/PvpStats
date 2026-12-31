using PvpStats.Helpers;
using PvpStats.Types.Event.CrystallineConflict;
using PvpStats.Types.Match.Timeline;
using System;
using System.Collections.Generic;
using Xunit;

namespace PvpStats.Tests.Stats;

public class AbilityUseTests {
    private static readonly DateTime Start = SampleMatch.Start;

    private static KeyActionEvent Use(uint action, float time, params string[] targets) =>
        new(Start.AddSeconds(time)) { ActionId = action, Actor = "a", Kind = KeyActionKind.Defensive, Targets = [.. targets] };
    private static ReplayStatus On(string player, uint id, float start, float end, float until) => new() { Player = player, Id = id, Start = start, End = end, Until = until };
    private static AbilityUseData.Uses Count(uint action, List<ReplayStatus>? statuses, params KeyActionEvent[] uses) =>
        AbilityUseData.Count(action, "a", uses, new() { Start = Start, Statuses = statuses }, Start.AddSeconds(240));

    [Fact]
    public void Paean_is_wasted_without_Wardens_Grace() {
        List<ReplayStatus> statuses = [
            //removed something right away
            On("b", ReplayStatusData.WardensGrace, 10.6f, 15.4f, 15.6f),
            //blocked something later
            On("a", ReplayStatusData.Paean, 40.6f, 49.8f, 50.6f),
            On("a", ReplayStatusData.WardensGrace, 50f, 54.8f, 55f),
            //ran out
            On("b", ReplayStatusData.Paean, 70.6f, 80.4f, 80.6f),
            //someone else's
            On("c", ReplayStatusData.WardensGrace, 72f, 76.8f, 77f),
        ];
        var uses = Count(AbilityUseData.PaeanAction, statuses, Use(29400, 10, "b"), Use(29400, 40), Use(29400, 70, "b"), Use(29400, 100));
        Assert.Equal((4, 2), (uses.Total, uses.Wasted));
        Assert.Equal(new Dictionary<string, int> { ["b"] = 1, ["a"] = 1 }, uses.WastedOn);
    }

    [Fact]
    public void Radiant_Aegis_is_wasted_if_the_barrier_runs_out() {
        List<ReplayStatus> statuses = [
            On("a", ReplayStatusData.RadiantAegis, 10.9f, 14f, 20.9f),
            On("b", ReplayStatusData.RadiantAegis, 40.9f, 50.7f, 50.9f),
            //still up when the match ended
            On("a", ReplayStatusData.RadiantAegis, 235.9f, 240f, 245.9f),
        ];
        var uses = Count(AbilityUseData.RadiantAegisAction, statuses, Use(29670, 10), Use(29670, 40, "b"), Use(29670, 235));
        Assert.Equal((3, 2), (uses.Total, uses.Wasted));
        Assert.Equal(new Dictionary<string, int> { ["b"] = 1, ["a"] = 1 }, uses.WastedOn);
    }

    [Fact]
    public void Unknown_in_matches_from_before_it_was_recorded() {
        Assert.Equal(new(1, null), Count(AbilityUseData.PaeanAction, null, Use(29400, 10)));
        Assert.Equal(new(1, null), Count(AbilityUseData.RadiantAegisAction, [On("a", 1343, 5, 6, 7)], Use(29670, 10)));
    }
}
