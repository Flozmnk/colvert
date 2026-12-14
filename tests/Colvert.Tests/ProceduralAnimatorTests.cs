using Colvert.Core.Animation;
using Colvert.Core.Behavior;

namespace Colvert.Tests;

public class ProceduralAnimatorTests
{
    [Fact]
    public void Walk_bobs_4px_at_4Hz_and_tilts_4deg()
    {
        double minY = 0, maxY = double.MinValue, maxRot = 0;
        int bounces = 0;
        bool airborne = false;
        for (int i = 1; i <= 1000; i++)
        {
            double t = i / 1000.0;
            var a = ProceduralAnimator.Compute(PetState.Walking, t, t, 10);
            minY = Math.Min(minY, a.OffsetY);
            maxY = Math.Max(maxY, a.OffsetY);
            maxRot = Math.Max(maxRot, Math.Abs(a.RotationDeg));
            if (a.OffsetY < -0.5) airborne = true;
            else if (airborne && a.OffsetY > -0.05) { bounces++; airborne = false; } // retour au sol
        }
        Assert.Equal(-4, minY, 2);
        Assert.True(maxY <= 0);
        Assert.Equal(4, maxRot, 2);
        Assert.Equal(4, bounces);
    }

    [Fact]
    public void Idle_breathes_scaleY_within_0_98_1_02()
    {
        for (double t = 0; t < 10; t += 0.05)
            Assert.InRange(ProceduralAnimator.Compute(PetState.Idle, t, t, 10).ScaleY, 0.98, 1.02);
    }

    [Fact]
    public void Landing_squash_1_2_by_0_8_recovers_after_150ms()
    {
        var hit = ProceduralAnimator.Compute(PetState.Idle, 0, 0, 0);
        Assert.Equal(1.2, hit.ScaleX, 6);
        Assert.Equal(0.8, hit.ScaleY, 6);

        var after = ProceduralAnimator.Compute(PetState.Idle, 0, 0, 0.15);
        Assert.Equal(1, after.ScaleX, 6);
        Assert.Equal(1, after.ScaleY, 6);
    }
}

public class ProceduralAnimatorStep2Tests
{
    [Fact]
    public void Glued_floats_3px_at_1Hz()
    {
        Assert.Equal(3, ProceduralAnimator.Compute(PetState.Glued, 0.25, 0, 10).OffsetY, 6);
        Assert.Equal(-3, ProceduralAnimator.Compute(PetState.Glued, 0.75, 0, 10).OffsetY, 6);
        Assert.Equal(0, ProceduralAnimator.Compute(PetState.Glued, 1.0, 0, 10).OffsetY, 6);
    }

    [Fact]
    public void Cornered_breathes_slowly()
    {
        for (double t = 0; t < 10; t += 0.05)
            Assert.InRange(ProceduralAnimator.Compute(PetState.Cornered, t, t, 10).ScaleY, 0.99, 1.01);
    }
}
