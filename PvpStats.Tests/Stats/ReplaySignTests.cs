using PvpStats.Helpers;
using System.Linq;
using Xunit;

namespace PvpStats.Tests.Stats;

public class ReplaySignTests {
    private const uint None = 0xE0000000;

    [Fact]
    public void Follows_a_mark_from_player_to_player() {
        ReplaySignTracker tracker = new();
        tracker.SeePlayer(1, "a");
        tracker.SeePlayer(2, "b");
        tracker.See(1f, [1, None]);
        tracker.See(2f, [1, 2]);
        tracker.See(3f, [2, None]);
        tracker.See(4f, [None, None]);
        tracker.See(5f, [2, None]);
        //9 isn't a player
        tracker.See(6f, [9, None]);
        Assert.Equal([("a", 0, 1f, 2f), ("b", 1, 2f, 2f), ("b", 0, 3f, 3f), ("b", 0, 5f, 5f)], tracker.Copy().Select(x => (x.Player, x.Sign, x.Start, x.End)));
    }
}
