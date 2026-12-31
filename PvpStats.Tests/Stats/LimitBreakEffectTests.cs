using PvpStats.Helpers;
using System.Numerics;
using Xunit;

namespace PvpStats.Tests.Stats;

public class LimitBreakEffectTests {
    [Fact]
    public void Frames_go_left_to_right_and_top_to_bottom() {
        var effect = new LimitBreakEffectData.Effect("", "", 1f, 30, 6);
        Assert.Equal(2f, effect.Seconds);
        Assert.Equal((new Vector2(0, 0), new Vector2(1 / 6f, 0.2f)), effect.FrameAt(0));
        //frame 7
        var (min, _) = effect.FrameAt(0.5f);
        Assert.Equal(1 / 6f, min.X, 4);
        Assert.Equal(0.2f, min.Y, 4);
        Assert.Equal(effect.FrameAt(1.99f), effect.FrameAt(5f));
    }
}
