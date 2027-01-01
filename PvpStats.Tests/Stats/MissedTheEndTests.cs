using PvpStats.Types.Event.CrystallineConflict;
using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PvpStats.Tests.Stats;

public class MissedTheEndTests {
    private static List<ProgressEvent> Points(params int[] points) =>
        [.. points.Select((x, i) => new ProgressEvent(SampleMatch.Start.AddSeconds(i * 10), x))];

    private static bool MissedTheEnd(int[] crystal, int[] astra, int[] umbra) => new CrystallineConflictMatchTimeline {
        CrystalPosition = Points(crystal),
        TeamProgress = new() { [CrystallineConflictTeamName.Astra] = Points(astra), [CrystallineConflictTeamName.Umbra] = Points(umbra) },
    }.MissedTheEnd();

    [Fact]
    public void True_when_progress_is_back_at_0() {
        Assert.True(MissedTheEnd([0, 500, 0], [0, 250, 0], [0]));
        Assert.True(MissedTheEnd([0, 500, 0], [0], [0, 100, 437, 0]));
    }

    [Fact]
    public void True_when_nothing_was_recorded() {
        Assert.True(MissedTheEnd([0], [0], [0]));
        Assert.True(new CrystallineConflictMatchTimeline().MissedTheEnd());
    }

    [Fact]
    public void False_when_the_match_was_seen_to_the_end() {
        Assert.False(MissedTheEnd([0, 500, 1000], [0, 250, 1000], [0]));
        Assert.False(MissedTheEnd([0, 20, -20], [0], [0]));
        //back before the end
        Assert.False(MissedTheEnd([0, 500, 0, 600], [0, 250, 0, 300], [0, 100]));
    }

    [Fact]
    public void Goes_by_time_and_not_by_list_order() {
        var astra = Points(0, 250, 1000);
        astra.Reverse();
        Assert.False(new CrystallineConflictMatchTimeline { TeamProgress = new() { [CrystallineConflictTeamName.Astra] = astra } }.MissedTheEnd());
    }
}
