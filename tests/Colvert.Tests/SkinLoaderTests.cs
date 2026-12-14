using Colvert.App.Skins;
using Colvert.Core.Behavior;

namespace Colvert.Tests;

public class SkinLoaderTests
{
    [Fact]
    public void Embedded_skin_has_all_14_poses_and_footY_in_0_5_1()
    {
        var skin = SkinLoader.LoadEmbedded();

        Assert.Equal(14, skin.Poses.Count());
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
        Assert.Equal(178, skin.ReferenceHeight);
    }
}
