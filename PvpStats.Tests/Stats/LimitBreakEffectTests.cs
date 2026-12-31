using PvpStats.Helpers;
using PvpStats.Types.Action;
using System.Linq;
using System.Numerics;
using Xunit;

namespace PvpStats.Tests.Stats;

public class LimitBreakEffectTests {
    [Fact]
    public void Frames_go_left_to_right_and_top_to_bottom() {
        var effect = new LimitBreakEffectData.Effect("", "", 1f, 30, 6);
        Assert.Equal(2f, effect.Seconds);
        Assert.Equal((new Vector2(0, 0), new Vector2(1 / 6f, 0.2f)), effect.Frame(effect.FrameNumber(0)));
        //frame 7
        var (min, _) = effect.Frame(effect.FrameNumber(0.5f));
        Assert.Equal(1 / 6f, min.X, 4);
        Assert.Equal(0.2f, min.Y, 4);
        Assert.Equal(effect.Frame(effect.FrameNumber(1.99f)), effect.Frame(effect.FrameNumber(5f)));
    }

    [Fact]
    public void Every_animation_has_its_picture() {
        var images = System.IO.Directory.GetFiles(System.IO.Path.Combine(Repo(), "images", "models")).Select(System.IO.Path.GetFileNameWithoutExtension);
        foreach(var effect in LimitBreakEffectData.Effects.Values.SelectMany(x => x)
            .Concat(new[] { true, false }.SelectMany(x => new[] { PersistentAreaEffectData.Placed((uint)LimitBreak.Mesotes2, x)!.Value, PersistentAreaEffectData.Placed(PersistentAreaEffectData.SaltedEarth, x)!.Value, PersistentAreaEffectData.Light(x) }))) {
            Assert.Contains(effect.Image, images);
            Assert.True(effect.RangeSeconds <= effect.Seconds, effect.Name);
        }
        Assert.All(LimitBreakEffectData.PetActions.Keys, x => Assert.Contains(LimitBreakEffectData.Effects[x], y => y.On == LimitBreakEffectData.Place.Pet));
    }

    private static string Repo([System.Runtime.CompilerServices.CallerFilePath] string file = "") => System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(file)!, "..", ".."));
}
