using Colvert.App.Skins;
using Colvert.Core.Behavior;

namespace Colvert.Tests;

public class SkinLoaderTests
{
    [Fact]
    public void Embedded_skin_has_all_14_poses_and_footY_in_0_5_1()
    {
        var skin = SkinLoader.LoadEmbedded();

        Assert.Equal(15, skin.Poses.Count());
        foreach (var pose in Enum.GetValues<Pose>())
        {
            var sp = skin.Get(pose);
            Assert.NotEmpty(sp.Frames);
            Assert.InRange(sp.FootY, 0.5, 1.0);
            Assert.True(sp.Frames[0].PixelHeight > 50);
            Assert.True(sp.HasLayers);
            Assert.Equal(sp.Frames[0].PixelWidth, sp.Head!.PixelWidth);
            Assert.InRange(sp.NeckY, 0.3, 0.9);
        }
        Assert.True(skin.ProfileFacesLeft);
        Assert.NotNull(skin.Get(Pose.Front).Blink);
        Assert.Equal(2, skin.Get(Pose.Front).Feet!.Count);
        Assert.NotEmpty(skin.Get(Pose.Profile).Feet!);
        Assert.Null(skin.Get(Pose.Joy).Blink);

        // 16 animations × 4 directions, 6 images chacune
        Assert.Equal(64, skin.ClipCount);
        foreach (var clip in new[] { "joy", "sing", "sleepy", "sleepy_sit", "think", "puzzled", "laugh", "happy_tears",
                                     "surprise", "shock", "angry", "furious", "sad", "cry", "love", "lovestruck" })
            foreach (var dir in Enum.GetValues<Colvert.Core.Animation.ClipDirection>())
            {
                var c = skin.Clip(clip, dir);
                Assert.NotNull(c);
                Assert.Equal(6, c!.Frames.Count);
                Assert.InRange(c.FootY, 0.6, 1.0);
            }
        Assert.Equal(178, skin.ReferenceHeight);
    }
}
