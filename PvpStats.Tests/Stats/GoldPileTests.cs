using PvpStats.Helpers;
using System.Numerics;
using Xunit;

namespace PvpStats.Tests.Stats;

public class GoldPileTests {
    [Fact]
    public void Finds_who_took_each_pile() {
        //real pile positions, two taken within 0.4s
        (float, Vector2)[] piles = [(50f, new(-59.7f, 27.4f)), (50.4f, new(-31.1f, 20.8f)), (90f, new(25.7f, 2.1f))];
        Assert.Equal([1, 0, -1], GoldPileData.Assign(piles, [(50.3f, new(-32f, 21f)), (50.1f, new(-58f, 28f))]));
    }

    [Fact]
    public void Nearest_player_gets_a_contested_pile() {
        (float, Vector2)[] piles = [(10f, new(0f, 0f)), (10f, new(5f, 0f))];
        Assert.Equal([1, 0], GoldPileData.Assign(piles, [(10f, new(3f, 0f)), (10f, new(1f, 0f))]));
    }

    [Theory]
    [InlineData(12f, 0f)] //too late
    [InlineData(10f, 20f)] //too far
    public void Ignores_pickups_elsewhere(float time, float x) {
        Assert.Equal([-1], GoldPileData.Assign([(10f, new(0f, 0f))], [(time, new(x, 0f))]));
    }
}
